using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.Security;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Fluxo Limpo & AAA de Apresentação do Planet Discover (Unity 6 UI Toolkit):
    /// 1. Tela de Apresentação + Login / Criar Conta (Login + Senha SEM Key, salvando no BD exclusivo do login)
    /// 2. Menu Principal Limpo (Continuar Jornada / Novo Jogo / Configurações / Trocar Conta / Sair)
    /// 3. Criação do Herói (Príncipe ou Princesa de ANU + Nome personalizado)
    /// 4. Prólogo Cinematográfico (Queda de ANU → 7 Cristais do Destino → Fase 1 Khar-Dûn)
    ///
    /// Paleta oficial harmonizada (Obsidian Space + Solar Gold + Aether Cyan + Titanium Pearl)
    /// aplicada em USS + inline (zero texto preto invisível, zero cantos brancos, 100% responsivo 720p→4K).
    /// </summary>
    public sealed class LoginAndMainMenuPanel : MonoBehaviour
    {
        private enum ButtonVariant
        {
            GoldPrimary,
            SapphireAction,
            DarkNeutral
        }

        // Paleta oficial harmonizada do Frontend AAA
        private static readonly Color ColSpaceVoid = new Color(0.020f, 0.032f, 0.075f, 1.00f);
        private static readonly Color ColCardBg = new Color(0.035f, 0.055f, 0.110f, 0.92f);
        private static readonly Color ColCardSubBg = new Color(0.052f, 0.082f, 0.155f, 0.90f);
        private static readonly Color ColGoldTitle = new Color(0.97f, 0.89f, 0.63f, 1.00f);
        private static readonly Color ColGoldBorder = new Color(0.84f, 0.70f, 0.33f, 0.80f);
        private static readonly Color ColGoldFill = new Color(0.89f, 0.74f, 0.32f, 1.00f);
        private static readonly Color ColGoldFillHover = new Color(0.96f, 0.83f, 0.45f, 1.00f);
        private static readonly Color ColGoldTextDark = new Color(0.035f, 0.055f, 0.100f, 1.00f);
        private static readonly Color ColCyanAccent = new Color(0.38f, 0.85f, 0.98f, 1.00f);
        private static readonly Color ColSapphireFill = new Color(0.075f, 0.170f, 0.295f, 0.96f);
        private static readonly Color ColSapphireHover = new Color(0.115f, 0.255f, 0.430f, 1.00f);
        private static readonly Color ColSapphireBorder = new Color(0.36f, 0.77f, 0.94f, 0.78f);
        private static readonly Color ColNeutralFill = new Color(0.068f, 0.098f, 0.170f, 0.92f);
        private static readonly Color ColNeutralHover = new Color(0.110f, 0.160f, 0.268f, 0.98f);
        private static readonly Color ColNeutralBorder = new Color(0.26f, 0.34f, 0.48f, 0.72f);
        private static readonly Color ColTextPrimary = new Color(0.95f, 0.97f, 1.00f, 1.00f);
        private static readonly Color ColTextMuted = new Color(0.73f, 0.82f, 0.92f, 1.00f);
        private static readonly Color ColInputBg = new Color(0.024f, 0.042f, 0.088f, 0.98f);
        private static readonly Color ColInputBorderIdle = new Color(0.31f, 0.47f, 0.65f, 0.75f);
        private static readonly Color ColInputBorderFocus = new Color(0.94f, 0.79f, 0.40f, 1.00f);
        private static readonly Color ColStatusBg = new Color(0.055f, 0.095f, 0.175f, 0.92f);
        private static readonly Color ColStatusBorder = new Color(0.32f, 0.62f, 0.86f, 0.55f);

        private UIThemeAndPanelManager _ui;
        private TextField _playerIdField;
        private TextField _emailField;
        private VisualElement _mainMenuContainer;
        private VisualElement _emailPromptOverlay;
        private TextField _emailPromptField;
        private Label _emailPromptStatus;
        private bool _emailPromptInFlight;
        public const string EmailPromptMessage = "Adicione seu e-mail pra proteger sua conta e liberar compras na Steam";
        private Label _playerIdLabel;
        public const string LoginIdentifierLabel = "E-MAIL OU USUÁRIO";
        public const string RegisterUsernameLabel = "USUÁRIO";
        public const string RegisterStatusHint = "Crie sua conta: e-mail, usuário e senha — todo progresso fica salvo na sua conta.";
        public const string LoginStatusHint = "Entre com seu e-mail ou usuário e a senha para carregar seu progresso.";
        private TextField _passwordField;
        private TextField _confirmPasswordField;
        private Label _statusLabel;
        private Label _menuAccountBadgeLabel;
        private Button _tabLoginBtn;
        private Button _tabRegisterBtn;
        private Button _submitAuthBtn;
        private bool _isRegisterTabActive;
        private VisualElement _loginFormGroup;
        private VisualElement _loginConnectingGroup;
        private Label _connectingStatusLabel;
        private VisualElement _connectingSpinner;
        private Button _switchAccountBtn;
        private float _spinnerAngle;
        private int _authRequestId;
        private bool _authInFlight;
        private VisualElement _autoLoginRow;
        private VisualElement _autoLoginCheckBox;
        private Label _autoLoginCheckMark;
        private Label _autoLoginLabel;
        private bool _autoLoginRememberChecked;
        private PersistentAuthSession _persistentSession;
        private LocalAccountRecord _connectingAccount;
        private float _connectingUntilUnscaled;
        private bool _persistentAutoLoginTried;
        private const float PersistentAutoLoginHoldSeconds = 1.6f;

        // Botões exclusivos de Modo DEV (ocultos por padrão!)
        private Button _loginWhiteboxBtn;
        private Button _menuWhiteboxBtn;
        private Button _continueJourneyBtn;

        // Estado da Criação do Herói
        private TextField _heroNameField;
        private bool _selectedHeroFemale;
        private string _selectedPortraitId = CharacterPortraitCatalog.DefaultMalePortraitId;
        private VisualElement _princeCard;
        private VisualElement _princessCard;
        private VisualElement _princePortraitFrame;
        private VisualElement _princessPortraitFrame;
        private VisualElement _princessSmileOverlay;

        // Estado do Prólogo
        private Label _prologueTitleLabel;
        private Label _prologueBodyLabel;
        private Label _prologueStepLabel;
        private Button _prologueAdvanceBtn;
        private int _prologueBeatIndex;

        // Fundo animado em vídeo loop (StreamingAssets/Videos/login_background_loop.mp4)
        private VisualElement _loginBackdropElement;
        private VisualElement _mainMenuBackdropElement;
        private VideoPlayer _loginBgVideoPlayer;
        private RenderTexture _loginBgVideoRt;
        private bool _loginBgVideoReady;

        private static readonly (string Title, string Body)[] PrologueBeats =
        {
            (
                "ATO 0 · A QUEDA DA CIDADELA DE ANU",
                "Nos confins da galáxia, a Cidadela Orbital de ANU guardava o equilíbrio do Éter.\n\n" +
                "Quando o Arquiteto Malakor rompeu os selos superiores, a lendária Espada do Destino " +
                "estilhaçou-se nos 7 Cristais do Destino — lançados através de mundos hostis."
            ),
            (
                "ATO 0 · O JURAMENTO DO PORTADOR",
                "Sob fogo orbital, o último Conselho entregou a você a centelha da linhagem real de ANU.\n\n" +
                "Sua missão: sobreviver à queda, reunir aliados lendários, forjar novamente a lâmina " +
                "e recuperar os 7 Cristais do Destino antes que o Eclipse consuma a galáxia."
            ),
            (
                "ATO 0 · IMPACTO EM KHAR-DÛN (FASE 1)",
                "A cápsula de emergência rasga a atmosfera cinzenta de Khar-Dûn e cai em meio a destroços.\n\n" +
                "Sem Base Planetária ainda — sua primeira batalha é sobreviver na Cratera da Nave, atravessar a Caverna dos 4 Pilares, " +
                "resgatar o que puder e alcançar sua Nave-Mãe para conquistar o primeiro planeta!"
            )
        };

        public ActivationKeyAuthority AuthAuthority { get; } = new ActivationKeyAuthority();
        public LocalAccountDatabaseService AccountDb { get; private set; }
        public LocalAccountRecord ActiveAccount { get; private set; }

        public string CurrentPlayerId => _playerIdField != null ? _playerIdField.value.Trim() : "";
        public string CurrentDisplayName => ActiveAccount != null ? ActiveAccount.Username : CurrentPlayerId;
        public string ActiveSessionToken { get; private set; }
        public bool IsRegisterMode => _isRegisterTabActive;

        public string CreatedHeroName => _heroNameField != null && !string.IsNullOrWhiteSpace(_heroNameField.value)
            ? _heroNameField.value.Trim()
            : (_selectedHeroFemale ? "Aelira" : "Kael");
        public bool CreatedHeroIsFemale => _selectedHeroFemale;
        public string SelectedPortraitId => CharacterPortraitCatalog.SanitizePortraitId(_selectedPortraitId, _selectedHeroFemale);
        public VisualElement PrinceCardElement => _princeCard;
        public VisualElement PrincessCardElement => _princessCard;
        public VisualElement PrincessSmileOverlayElement => _princessSmileOverlay;
        public float FemaleSmileOverlayOpacity =>
            _princessSmileOverlay != null && _princessSmileOverlay.style.opacity.keyword == StyleKeyword.Undefined
                ? _princessSmileOverlay.style.opacity.value
                : 0f;
        public bool IsFemaleSmileOverlayVisible => FemaleSmileOverlayOpacity >= 0.99f;

        public bool IsWhiteboxButtonVisibleInLogin => _loginWhiteboxBtn != null && _loginWhiteboxBtn.style.display != DisplayStyle.None;
        public bool IsWhiteboxButtonVisibleInMenu => _menuWhiteboxBtn != null && _menuWhiteboxBtn.style.display != DisplayStyle.None;

        public event Action<string, string, bool> OnLoginConfirmed;
        public event Action<LocalAccountRecord, LocalJsonSaveRepository> OnAccountAuthenticated;
        public event Action OnContinueGameClicked;
        public event Action OnNewGameClicked;
        public event Action<string, bool> OnHeroCreationConfirmed;
        public event Action OnPrologueFinishedStartChapter01;
        public event Action OnEnterWhiteboxTestArenaClicked;
        public event Action OnOpenSettingsClicked;
        public event Action OnLogoutRequested;

        public void Initialize(UIThemeAndPanelManager uiManager, string customAccountDbBaseDirectory = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            AccountDb = new LocalAccountDatabaseService(customAccountDbBaseDirectory);
            var sessionStore = new LocalEncryptedAuthSessionStore(customAccountDbBaseDirectory);
            _persistentSession = new PersistentAuthSession(
                sessionStore,
                CreateAccountBackend(new LocalAccountAuthProvider(AccountDb), sessionStore, customAccountDbBaseDirectory));

            BuildLoginPanel();
            BuildMainMenuPanel();
            BuildHeroCreationPanel();
            BuildProloguePanel();
            EnsureLoginBackgroundVideoPlayer();

            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
            DevModeController.OnDevModeChanged += HandleDevModeChanged;
            RefreshDevOnlyButtons();
        }

        private bool _testAutoLoginTried;

        /// <summary>
        /// Banco de contas da VPS no jogo de verdade; banco local nos testes (pasta customizada),
        /// fora do Play, no playtest automatizado (TestAutoLogin) ou com PLANET_DISCOVER_OFFLINE=1.
        /// </summary>
        private static IAccountBackend CreateAccountBackend(
            LocalAccountAuthProvider local,
            ISessionStore store,
            string customAccountDbBaseDirectory)
        {
            bool forceLocal = !string.IsNullOrEmpty(customAccountDbBaseDirectory)
                              || !Application.isPlaying
                              || Environment.GetEnvironmentVariable("PLANET_DISCOVER_OFFLINE") == "1"
                              || TestAutoLogin.TryGetCredentials(out _, out _, out _);
            if (forceLocal) return local;
            var api = new VpsAccountApiClient(BackendEndpointConfig.ResolveApiBaseUrl(), new UnityWebRequestVpsTransport());
            return new VpsAccountBackend(local, store, api);
        }

        private void Update()
        {
            if (!_testAutoLoginTried && _ui != null && _ui.ActivePanel == ExclusivePanelId.Login)
            {
                _testAutoLoginTried = true;
                TryRunTestAutoLogin();
                if (_ui.ActivePanel == ExclusivePanelId.Login)
                    TryBeginPersistentAutoLogin();
            }
            if (_connectingAccount != null && Time.unscaledTime >= _connectingUntilUnscaled)
                CompletePersistentAutoLogin();
            if (_connectingSpinner != null && _loginConnectingGroup != null &&
                _loginConnectingGroup.resolvedStyle.display == DisplayStyle.Flex)
            {
                _spinnerAngle = (_spinnerAngle + Time.unscaledDeltaTime * 300f) % 360f;
                _connectingSpinner.style.rotate = new Rotate(new Angle(_spinnerAngle, AngleUnit.Degree));
            }
            if (_loginBgVideoPlayer == null || _ui == null) return;
            bool showVideo = _ui.ActivePanel == ExclusivePanelId.Login || _ui.ActivePanel == ExclusivePanelId.MainMenu;
            if (showVideo)
            {
                if (_loginBgVideoReady && !_loginBgVideoPlayer.isPlaying)
                    _loginBgVideoPlayer.Play();
            }
            else if (_loginBgVideoPlayer.isPlaying)
            {
                _loginBgVideoPlayer.Pause();
            }
        }

        /// <summary>Playtest automatizado local (ver TestAutoLogin): entra, ou cria a conta se ela não existir.</summary>
        private void TryRunTestAutoLogin()
        {
            if (!TestAutoLogin.TryGetCredentials(out string user, out string pass, out string reason))
            {
                if (reason != "disabled") Debug.LogWarning("[TestAutoLogin] " + reason);
                return;
            }
            bool ok = SubmitLogin(user, pass, out string msg, applyRememberPreference: false);
            bool created = false;
            if (!ok && AccountDb != null && !AccountDb.AccountExists(user))
            {
                ok = SubmitRegister(user, pass, pass, out msg);
                created = ok;
            }
            Debug.Log($"[TestAutoLogin] usuario='{user}' ok={ok} contaCriada={created}" + (ok ? string.Empty : " motivo='" + msg + "'"));
        }

        private void EnsureLoginBackgroundVideoPlayer()
        {
            if (!Application.isPlaying) return;
            // Modo leve (render por software): o vídeo 1080p decodificado + blit fullscreen custa caro; fica o key art estático.
            if (PerformanceProfile.IsLowSpec) return;
            string videoPath = Path.Combine(Application.streamingAssetsPath, "Videos", "login_background_loop.mp4");
            if (!File.Exists(videoPath)) return;

            if (_loginBgVideoRt == null)
            {
                _loginBgVideoRt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32)
                {
                    name = "PD_LoginBgVideoRT",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                _loginBgVideoRt.Create();
            }

            if (_loginBgVideoPlayer == null)
            {
                _loginBgVideoPlayer = gameObject.AddComponent<VideoPlayer>();
                _loginBgVideoPlayer.playOnAwake = false;
                _loginBgVideoPlayer.isLooping = true;
                _loginBgVideoPlayer.skipOnDrop = true;
                _loginBgVideoPlayer.audioOutputMode = VideoAudioOutputMode.None; // Preserva BGM do menu!
                _loginBgVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
                _loginBgVideoPlayer.targetTexture = _loginBgVideoRt;
                _loginBgVideoPlayer.aspectRatio = VideoAspectRatio.FitOutside;
                _loginBgVideoPlayer.source = VideoSource.Url;
                _loginBgVideoPlayer.url = new Uri(videoPath).AbsoluteUri;
                _loginBgVideoPlayer.prepareCompleted += OnLoginBgVideoPrepared;
                _loginBgVideoPlayer.Prepare();
            }
        }

        private void OnLoginBgVideoPrepared(VideoPlayer vp)
        {
            _loginBgVideoReady = true;
            if (_loginBgVideoRt == null) return;
            var bg = new StyleBackground(Background.FromRenderTexture(_loginBgVideoRt));
            if (_loginBackdropElement != null)
            {
                _loginBackdropElement.style.backgroundImage = bg;
                _loginBackdropElement.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            if (_mainMenuBackdropElement != null)
            {
                _mainMenuBackdropElement.style.backgroundImage = bg;
                _mainMenuBackdropElement.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            if (_ui != null && (_ui.ActivePanel == ExclusivePanelId.Login || _ui.ActivePanel == ExclusivePanelId.MainMenu))
                vp.Play();
        }

        private void OnDestroy()
        {
            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
            if (_loginBgVideoPlayer != null)
            {
                _loginBgVideoPlayer.prepareCompleted -= OnLoginBgVideoPrepared;
                _loginBgVideoPlayer.Stop();
            }
            if (_loginBgVideoRt != null)
            {
                _loginBgVideoRt.Release();
                Destroy(_loginBgVideoRt);
                _loginBgVideoRt = null;
            }
        }

        private void HandleDevModeChanged(bool _) => RefreshDevOnlyButtons();

        public void RefreshDevOnlyButtons()
        {
            DevModeController.ApplyDevVisibility(_loginWhiteboxBtn);
            DevModeController.ApplyDevVisibility(_menuWhiteboxBtn);
        }

        public void RefreshContinueButtonAvailability(bool hasSavedGame)
        {
            if (_continueJourneyBtn == null) return;
            _continueJourneyBtn.text = hasSavedGame
                ? "CONTINUAR JORNADA  ▸"
                : "CONTINUAR (SEM SAVE)";
            _continueJourneyBtn.style.opacity = hasSavedGame ? 1.0f : 0.68f;
        }

        public void SetAuthMode(bool registerMode)
        {
            _isRegisterTabActive = registerMode;
            if (_emailField != null)
            {
                VisualElement emailRow = _emailField;
                for (var p = _emailField.parent; p != null; p = p.parent)
                {
                    if (p.name == "email_row") { emailRow = p; break; }
                }
                emailRow.style.display = registerMode ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_playerIdLabel != null)
                _playerIdLabel.text = registerMode ? RegisterUsernameLabel : LoginIdentifierLabel;
            if (_playerIdField != null)
                _playerIdField.maxLength = registerMode ? AccountInputRules.UsernameMaxLength : AccountInputRules.EmailMaxLength;
            if (_confirmPasswordField != null)
            {
                VisualElement targetToToggle = _confirmPasswordField;
                for (var p = _confirmPasswordField.parent; p != null; p = p.parent)
                {
                    if (p.name == "confirm_password_row")
                    {
                        targetToToggle = p;
                        break;
                    }
                }
                targetToToggle.style.display = registerMode ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_submitAuthBtn != null)
                _submitAuthBtn.text = registerMode ? "CRIAR CONTA & ENTRAR  ▸" : "ENTRAR NO JOGO  ▸";

            ApplyTabVisual(_tabLoginBtn, active: !registerMode);
            ApplyTabVisual(_tabRegisterBtn, active: registerMode);

            if (_statusLabel != null)
            {
                _statusLabel.style.color = ColTextMuted;
                _statusLabel.text = registerMode ? RegisterStatusHint : LoginStatusHint;
            }
        }

        public void SelectHeroGender(bool isFemale)
        {
            bool prevDefault = _heroNameField != null &&
                               (string.Equals(_heroNameField.value, "Kael", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(_heroNameField.value, "Aelira", StringComparison.OrdinalIgnoreCase) ||
                                string.IsNullOrWhiteSpace(_heroNameField.value));
            _selectedHeroFemale = isFemale;
            _selectedPortraitId = CharacterPortraitCatalog.DefaultPortraitId(isFemale);
            if (prevDefault && _heroNameField != null)
                _heroNameField.value = isFemale ? "Aelira" : "Kael";
            RefreshHeroCreationSelectionVisuals();
        }

        public void OpenPrologueSequence()
        {
            _prologueBeatIndex = 0;
            RefreshPrologueBeat();
            _ui.OpenExclusive(ExclusivePanelId.PrologueIntro);
        }

        public bool SubmitRegister(string username, string password, string confirmPassword, out string message)
        {
            if (AccountDb == null) AccountDb = new LocalAccountDatabaseService();
            bool registered = _persistentSession != null
                ? _persistentSession.Register(username, password, confirmPassword, out var account, out message)
                : AccountDb.RegisterAccount(username, password, confirmPassword, out account, out message);
            if (!registered)
                return false;

            CompleteAccountSignIn(account, applyRememberPreference: true);
            return true;
        }

        /// <summary>Cadastro com e-mail (obrigatório na conta da VPS).</summary>
        public bool SubmitRegister(string email, string username, string password, string confirmPassword, out string message)
        {
            if (AccountDb == null) AccountDb = new LocalAccountDatabaseService();
            message = AccountInputRules.ValidateRegistration(email, username, password, confirmPassword);
            if (message != null) return false;
            if (_persistentSession == null) return SubmitRegister(username, password, confirmPassword, out message);
            if (!_persistentSession.Register(email, username, password, confirmPassword, out var account, out message))
                return false;
            CompleteAccountSignIn(account, applyRememberPreference: true);
            return true;
        }

        public bool SubmitLogin(string username, string password, out string message)
        {
            return SubmitLogin(username, password, out message, applyRememberPreference: true);
        }

        /// <param name="applyRememberPreference">
        /// True no envio do formulário (emite ou apaga a sessão de 30 dias conforme o checkbox).
        /// False no login automático de teste e na retomada da sessão — não mexe no token salvo.
        /// </param>
        public bool SubmitLogin(string username, string password, out string message, bool applyRememberPreference)
        {
            if (AccountDb == null) AccountDb = new LocalAccountDatabaseService();
            bool loggedIn = _persistentSession != null
                ? _persistentSession.Login(username, password, out var account, out message)
                : AccountDb.LoginAccount(username, password, out account, out message);
            if (!loggedIn)
                return false;

            CompleteAccountSignIn(account, applyRememberPreference);
            return true;
        }

        private void CompleteAccountSignIn(LocalAccountRecord account, bool applyRememberPreference)
        {
            ActiveAccount = account;
            ActiveSessionToken = $"tok_{account.AccountId}_{DateTime.UtcNow.Ticks}";
            if (_menuAccountBadgeLabel != null)
                _menuAccountBadgeLabel.text = $"CONTA: {account.Username.ToUpperInvariant()}  ·  SAVE ISOLADO";

            if (applyRememberPreference && _persistentSession != null)
            {
                if (_autoLoginRememberChecked)
                    _persistentSession.Remember(account);
                else
                    _persistentSession.Forget(account.AccountId);
            }

            EnterSignedIn(account);
        }

        /// <summary>Entra no menu com a conta já autenticada (e a preferência de 30 dias já aplicada).</summary>
        private void EnterSignedIn(LocalAccountRecord account)
        {
            var userRepo = _persistentSession != null
                ? _persistentSession.CreateSaveRepositoryForAccount(account)
                : AccountDb.CreateSaveRepositoryForAccount(account);
            OnAccountAuthenticated?.Invoke(account, userRepo);
            OnLoginConfirmed?.Invoke(account.AccountId, account.Username, false);
            _ui.OpenExclusive(ExclusivePanelId.MainMenu);
            MaybeShowEmailPrompt();
        }

        // =====================================================================
        // CONTA SEM E-MAIL — pedido pós-login (volta a cada login até salvar)
        // =====================================================================

        private IAccountEmailLinking EmailLinking => _persistentSession?.Auth as IAccountEmailLinking;

        public bool IsEmailPromptVisible =>
            _emailPromptOverlay != null && _emailPromptOverlay.parent != null && _emailPromptOverlay.style.display != DisplayStyle.None;

        private void MaybeShowEmailPrompt()
        {
            var linking = EmailLinking;
            if (linking == null || !linking.NeedsEmail || _mainMenuContainer == null) { HideEmailPrompt(); return; }
            EnsureEmailPromptBuilt();
            _emailPromptField.value = string.Empty;
            _emailPromptStatus.style.color = ColTextMuted;
            _emailPromptStatus.text = "Seu e-mail vira a identidade da conta. Você só define uma vez.";
            if (_emailPromptOverlay.parent != _mainMenuContainer) _mainMenuContainer.Add(_emailPromptOverlay);
            _emailPromptOverlay.style.display = DisplayStyle.Flex;
            _emailPromptOverlay.BringToFront();
        }

        public void DismissEmailPrompt() => HideEmailPrompt();

        private void HideEmailPrompt()
        {
            if (_emailPromptOverlay != null) _emailPromptOverlay.style.display = DisplayStyle.None;
        }

        /// <summary>Botão Salvar: valida no cliente, envia à VPS e fecha quando der certo.</summary>
        public void SubmitEmailPrompt(string email, Action<AuthResult> onFinished = null)
        {
            if (_emailPromptInFlight) return;
            var linking = EmailLinking;
            string invalid = AccountInputRules.ValidateEmail(email);
            if (invalid != null || linking == null)
            {
                var fail = AuthResult.Fail(invalid ?? VpsAccountBackend.SetEmailOfflineMessage);
                ShowEmailPromptStatus(fail.Message, ok: false);
                onFinished?.Invoke(fail);
                return;
            }
            _emailPromptInFlight = true;
            ShowEmailPromptStatus("Salvando e-mail…", ok: true);
            linking.SetEmailAsync(email, r =>
            {
                _emailPromptInFlight = false;
                if (r != null && r.Ok)
                {
                    if (r.Account != null) ActiveAccount = r.Account;
                    HideEmailPrompt();
                }
                else ShowEmailPromptStatus(r?.Message ?? "Não foi possível salvar o e-mail.", ok: false);
                onFinished?.Invoke(r ?? AuthResult.Fail("Não foi possível salvar o e-mail."));
            });
        }

        private void ShowEmailPromptStatus(string msg, bool ok)
        {
            if (_emailPromptStatus == null) return;
            _emailPromptStatus.text = msg;
            _emailPromptStatus.style.color = ok ? new Color(0.55f, 0.96f, 0.76f, 1f) : new Color(1.0f, 0.56f, 0.48f, 1f);
        }

        private void EnsureEmailPromptBuilt()
        {
            if (_emailPromptOverlay != null) return;
            var overlay = new VisualElement { name = "email_prompt_overlay", pickingMode = PickingMode.Position };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.right = 0; overlay.style.top = 0; overlay.style.bottom = 0;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.backgroundColor = new Color(0.012f, 0.020f, 0.048f, 0.72f); // véu cósmico sobre o menu

            var card = CreateFrontendCard(440f);
            card.name = "email_prompt_card";
            ApplyLoginCardGlassFrame(card);

            var title = new Label("PROTEJA SUA CONTA");
            title.style.color = ColCyanAccent;
            title.style.fontSize = 16;
            title.style.letterSpacing = 2;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 6;
            card.Add(title);

            var msg = new Label(EmailPromptMessage) { name = "email_prompt_message" };
            msg.style.color = Color.white;
            msg.style.fontSize = 13;
            msg.style.whiteSpace = WhiteSpace.Normal;
            msg.style.unityTextAlign = TextAnchor.MiddleCenter;
            msg.style.marginBottom = 12;
            card.Add(msg);

            var row = CreateArtworkLoginFieldRow("icon_login_user", "E-MAIL", out _emailPromptField, isPassword: false, maxLength: AccountInputRules.EmailMaxLength,
                onEnterSubmit: () => SubmitEmailPrompt(_emailPromptField.value));
            row.name = "email_prompt_row";
            _emailPromptField.name = "email_prompt_field";
            card.Add(row);

            _emailPromptStatus = CreateStatusBanner("");
            _emailPromptStatus.name = "email_prompt_status";
            card.Add(_emailPromptStatus);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.SpaceBetween;
            var save = CreateStyledButton("SALVAR", ButtonVariant.GoldPrimary, () => SubmitEmailPrompt(_emailPromptField.value), height: 42f);
            save.name = "email_prompt_save_btn";
            ApplyGoldPrimaryButtonArt(save);
            save.style.width = Length.Percent(48.5f);
            save.style.marginBottom = 0;
            var later = CreateStyledButton("DEPOIS", ButtonVariant.DarkNeutral, DismissEmailPrompt, height: 42f);
            later.name = "email_prompt_later_btn";
            later.style.width = Length.Percent(48.5f);
            later.style.marginBottom = 0;
            buttons.Add(save);
            buttons.Add(later);
            card.Add(buttons);

            overlay.Add(card);
            _emailPromptOverlay = overlay;
        }


        private void RequestLogout()
        {
            HideEmailPrompt();
            CancelPendingPersistentAutoLoginVisual();
            _persistentSession?.SignOut(ActiveAccount != null ? ActiveAccount.AccountId : null);
            LocalAccountDatabaseService.LogoutActiveSession();
            GameInputBindings.LoadForAccount(InputBindingMap.DefaultAccountId);
            OnLogoutRequested?.Invoke();
            _ui.OpenExclusive(ExclusivePanelId.Login);
        }

        // =====================================================================
        // LOGIN / CADASTRO / RETOMADA ASSÍNCRONOS — "Conectando…" com spinner no card,
        // sem congelar a tela (timeout de 5 s no transporte da VPS).
        // =====================================================================

        public bool IsAuthInFlight => _authInFlight;

        /// <summary>Testes: troca o backend de contas (ex.: VPS falsa) mantendo a fachada.</summary>
        public void UseAccountBackendForTests(IAccountBackend backend, string customAccountDbBaseDirectory)
        {
            if (backend == null) throw new ArgumentNullException(nameof(backend));
            _persistentSession = new PersistentAuthSession(new LocalEncryptedAuthSessionStore(customAccountDbBaseDirectory), backend);
        }

        public PersistentAuthSession AuthSession => _persistentSession;
        public bool IsConnectingVisible =>
            _loginConnectingGroup != null && _loginConnectingGroup.style.display == DisplayStyle.Flex;

        private void ShowConnecting(string text, bool showSwitchAccount)
        {
            if (_connectingStatusLabel != null)
                _connectingStatusLabel.text = text;
            if (_switchAccountBtn != null)
                _switchAccountBtn.style.display = showSwitchAccount ? DisplayStyle.Flex : DisplayStyle.None;
            if (_loginFormGroup != null)
                _loginFormGroup.style.display = DisplayStyle.None;
            if (_loginConnectingGroup != null)
                _loginConnectingGroup.style.display = DisplayStyle.Flex;
        }

        private void HideConnecting()
        {
            if (_loginConnectingGroup != null)
                _loginConnectingGroup.style.display = DisplayStyle.None;
            if (_loginFormGroup != null)
                _loginFormGroup.style.display = DisplayStyle.Flex;
        }

        private void ShowAuthStatus(string msg, bool ok)
        {
            if (_statusLabel == null || string.IsNullOrEmpty(msg)) return;
            _statusLabel.text = msg;
            _statusLabel.style.color = ok ? new Color(0.55f, 0.96f, 0.76f, 1f) : new Color(1.0f, 0.56f, 0.48f, 1f);
        }

        /// <summary>
        /// Envio do formulário sem bloquear: mostra "Conectando…" + spinner, chama a VPS
        /// e, se o checkbox de 30 dias estiver marcado, promove a sessão antes de entrar.
        /// </summary>
        /// <param name="username">Cadastro: usuário. Login: e-mail ou usuário.</param>
        /// <param name="email">E-mail do cadastro (obrigatório; ignorado no login).</param>
        public void SubmitAuthAsync(string username, string password, string confirmPassword, bool register, Action<AuthResult> onFinished = null, string email = null)
        {
            if (_authInFlight) return;
            if (AccountDb == null) AccountDb = new LocalAccountDatabaseService();
            if (_persistentSession == null)
            {
                bool ok = register ? SubmitRegister(username, password, confirmPassword, out string m)
                                   : SubmitLogin(username, password, out m);
                onFinished?.Invoke(ok ? AuthResult.Success(ActiveAccount, m) : AuthResult.Fail(m));
                return;
            }

            // Validação no cliente (mesmas regras do servidor): erro exato na hora, sem ir à rede.
            string invalid = register
                ? AccountInputRules.ValidateRegistration(email, username, password, confirmPassword)
                : AccountInputRules.ValidateLogin(username, password);
            if (invalid != null)
            {
                ShowAuthStatus(invalid, ok: false);
                onFinished?.Invoke(AuthResult.Fail(invalid));
                return;
            }

            int req = ++_authRequestId;
            _authInFlight = true;
            ShowConnecting(register ? "Criando conta…" : "Conectando…", showSwitchAccount: false);

            Action<AuthResult> onResult = r =>
            {
                if (req != _authRequestId) return;
                if (r == null || !r.Ok)
                {
                    _authInFlight = false;
                    HideConnecting();
                    ShowAuthStatus(r?.Message ?? "Falha ao conectar.", ok: false);
                    onFinished?.Invoke(r ?? AuthResult.Fail("Falha ao conectar."));
                    return;
                }

                Action enter = () =>
                {
                    if (req != _authRequestId) return;
                    _authInFlight = false;
                    HideConnecting();
                    ShowAuthStatus(r.Message, ok: true);
                    EnterSignedIn(r.Account);
                    onFinished?.Invoke(r);
                };

                if (_autoLoginRememberChecked)
                {
                    if (_connectingStatusLabel != null) _connectingStatusLabel.text = "Salvando sessão de 30 dias…";
                    _persistentSession.RememberAsync(r.Account, enter);
                }
                else
                {
                    _persistentSession.Forget(r.Account.AccountId);
                    enter();
                }
            };

            if (register)
                _persistentSession.RegisterAsync(email, username, password, confirmPassword, onResult);
            else
                _persistentSession.LoginAsync(username, password, onResult);
        }

        private void TryBeginPersistentAutoLogin()
        {
            if (_persistentAutoLoginTried) return;
            _persistentAutoLoginTried = true;
            if (_persistentSession == null || _authInFlight) return;
            if (!_persistentSession.TryPeekStoredSession(out var stored)) return;

            int req = ++_authRequestId;
            _authInFlight = true;
            string name = string.IsNullOrEmpty(stored.DisplayName) ? "" : stored.DisplayName;
            ShowConnecting($"Conectando como {name}…", showSwitchAccount: true);
            float startedAt = Time.unscaledTime;

            _persistentSession.TryResumeAsync(r =>
            {
                if (req != _authRequestId)
                {
                    // TROCAR CONTA durante a validação: descarta a retomada que chegou atrasada.
                    if (r != null && r.Ok && !_authInFlight && ActiveAccount == null)
                        LocalAccountDatabaseService.LogoutActiveSession();
                    return;
                }
                if (r == null || !r.Ok)
                {
                    _authInFlight = false;
                    HideConnecting();
                    if (r != null && !string.IsNullOrEmpty(r.Message) && r.Message != "Nenhuma sessão persistente.")
                        ShowAuthStatus(r.Message, ok: false);
                    return;
                }
                // Segura "Conectando como …" um instante para dar tempo de TROCAR CONTA.
                _connectingAccount = r.Account;
                _connectingUntilUnscaled = startedAt + PersistentAutoLoginHoldSeconds;
            });
        }

        private void CancelPendingPersistentAutoLoginVisual()
        {
            _connectingAccount = null;
            _authRequestId++;
            _authInFlight = false;
            HideConnecting();
        }

        private void CancelPersistentAutoLogin()
        {
            string accountId = _connectingAccount != null ? _connectingAccount.AccountId : null;
            if (accountId == null && _persistentSession != null && _persistentSession.TryPeekStoredSession(out var stored))
                accountId = stored.AccountId;
            CancelPendingPersistentAutoLoginVisual();
            _persistentSession?.Forget(accountId);
        }

        private void CompletePersistentAutoLogin()
        {
            var account = _connectingAccount;
            _connectingAccount = null;
            if (account == null) return;
            _authInFlight = false;
            HideConnecting();
            CompleteAccountSignIn(account, applyRememberPreference: false);
        }

        public bool TryValidateAndAuthenticate(out string statusMessage)
        {
            string user = _playerIdField != null ? _playerIdField.value : string.Empty;
            string pass = _passwordField != null ? _passwordField.value : string.Empty;
            string confirm = _confirmPasswordField != null ? _confirmPasswordField.value : pass;

            if (_isRegisterTabActive)
                return SubmitRegister(_emailField != null ? _emailField.value : string.Empty, user, pass, confirm, out statusMessage);

            return SubmitLogin(user, pass, out statusMessage);
        }

        // =====================================================================
        // HELPERS DE DESIGN AAA (100% INLINE + RESPONSIVO + ZERO CONTRASTE QUEBRADO)
        // =====================================================================

        private static VisualElement CreateFullscreenBackdrop(
            UIThemeAndPanelManager ui,
            string artKey,
            Align horizontalAlign,
            float leftPercent = 0f,
            bool dimFullBackdrop = false)
        {
            var rootOverlay = new VisualElement();
            rootOverlay.AddToClassList("pd-fullscreen-bg");
            rootOverlay.pickingMode = PickingMode.Position;
            rootOverlay.style.position = Position.Absolute;
            rootOverlay.style.left = 0;
            rootOverlay.style.top = 0;
            rootOverlay.style.right = 0;
            rootOverlay.style.bottom = 0;
            rootOverlay.style.width = Length.Percent(100);
            rootOverlay.style.height = Length.Percent(100);
            rootOverlay.style.flexGrow = 1;
            rootOverlay.style.backgroundColor = ColSpaceVoid;
            rootOverlay.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            rootOverlay.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            rootOverlay.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            rootOverlay.style.alignItems = horizontalAlign;
            rootOverlay.style.justifyContent = Justify.Center;
            rootOverlay.style.paddingTop = Length.Percent(3);
            rootOverlay.style.paddingBottom = Length.Percent(3);
            rootOverlay.style.paddingRight = Length.Percent(4);
            rootOverlay.style.paddingLeft = leftPercent > 0f ? Length.Percent(leftPercent) : Length.Percent(4);
            ui.ApplyArtIfPresent(rootOverlay, artKey);

            // Véu escuro cinematográfico para harmonizar o contraste com o papel de parede 100% fullscreen
            var scrim = new VisualElement();
            scrim.pickingMode = PickingMode.Ignore;
            scrim.style.position = Position.Absolute;
            scrim.style.left = 0;
            scrim.style.top = 0;
            scrim.style.right = 0;
            scrim.style.bottom = 0;
            scrim.style.backgroundColor = dimFullBackdrop
                ? new Color(0.015f, 0.025f, 0.055f, 0.62f)
                : new Color(0.012f, 0.020f, 0.048f, 0.30f);
            rootOverlay.Add(scrim);

            return rootOverlay;
        }

        private static VisualElement CreateFrontendCard(float maxWidthPx)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-frontend-card");
            card.style.width = Length.Percent(100);
            card.style.maxWidth = maxWidthPx;
            card.style.maxHeight = Length.Percent(94);
            card.style.backgroundColor = ColCardBg;
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 1.5f;
            card.style.borderLeftWidth = 1.5f;
            card.style.borderRightWidth = 1.5f;
            card.style.borderTopColor = ColCyanAccent;
            card.style.borderBottomColor = ColGoldBorder;
            card.style.borderLeftColor = new Color(ColGoldBorder.r, ColGoldBorder.g, ColGoldBorder.b, 0.52f);
            card.style.borderRightColor = new Color(ColGoldBorder.r, ColGoldBorder.g, ColGoldBorder.b, 0.52f);
            card.style.borderTopLeftRadius = 12;
            card.style.borderTopRightRadius = 12;
            card.style.borderBottomLeftRadius = 12;
            card.style.borderBottomRightRadius = 12;
            card.style.paddingTop = 24;
            card.style.paddingBottom = 22;
            card.style.paddingLeft = 28;
            card.style.paddingRight = 28;
            return card;
        }

        private static VisualElement CreateGoldDivider()
        {
            var line = new VisualElement();
            line.style.height = 1;
            line.style.width = Length.Percent(100);
            line.style.backgroundColor = new Color(0.84f, 0.70f, 0.33f, 0.36f);
            line.style.marginTop = 10;
            line.style.marginBottom = 16;
            return line;
        }

        private static Label CreateStatusBanner(string text)
        {
            var lbl = new Label(text);
            lbl.style.backgroundColor = ColStatusBg;
            lbl.style.color = ColTextMuted;
            lbl.style.fontSize = 11;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.paddingTop = 7;
            lbl.style.paddingBottom = 7;
            lbl.style.paddingLeft = 12;
            lbl.style.paddingRight = 12;
            lbl.style.marginBottom = 10;
            lbl.style.borderTopWidth = 1;
            lbl.style.borderBottomWidth = 1;
            lbl.style.borderLeftWidth = 3;
            lbl.style.borderRightWidth = 1;
            lbl.style.borderTopColor = ColStatusBorder;
            lbl.style.borderBottomColor = ColStatusBorder;
            lbl.style.borderLeftColor = ColCyanAccent;
            lbl.style.borderRightColor = ColStatusBorder;
            lbl.style.borderTopLeftRadius = 6;
            lbl.style.borderTopRightRadius = 6;
            lbl.style.borderBottomLeftRadius = 6;
            lbl.style.borderBottomRightRadius = 6;
            return lbl;
        }

        private static void ApplyTabVisual(Button btn, bool active)
        {
            if (btn == null) return;
            Color bg = active ? ColGoldFill : ColNeutralFill;
            Color fg = active ? ColGoldTextDark : ColTextMuted;
            Color border = active ? new Color(1f, 0.94f, 0.72f, 1f) : ColNeutralBorder;

            btn.style.backgroundColor = bg;
            btn.style.color = fg;
            btn.style.borderTopWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            btn.style.borderTopColor = border;
            btn.style.borderBottomColor = border;
            btn.style.borderLeftColor = border;
            btn.style.borderRightColor = border;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.fontSize = 13;
            btn.style.height = 36;
        }

        private static Button CreateStyledButton(string label, ButtonVariant variant, Action onClick, float height = 42f)
        {
            var btn = new Button(onClick) { text = label };
            Color bg, bgHover, fg, border, borderHover;
            string cssClass;

            switch (variant)
            {
                case ButtonVariant.GoldPrimary:
                    cssClass = "pd-btn-gold";
                    bg = ColGoldFill;
                    bgHover = ColGoldFillHover;
                    fg = ColGoldTextDark;
                    border = new Color(1.0f, 0.95f, 0.74f, 1.0f);
                    borderHover = Color.white;
                    break;
                case ButtonVariant.SapphireAction:
                    cssClass = "pd-btn-sapphire";
                    bg = ColSapphireFill;
                    bgHover = ColSapphireHover;
                    fg = ColTextPrimary;
                    border = ColSapphireBorder;
                    borderHover = ColCyanAccent;
                    break;
                default:
                    cssClass = "pd-btn-neutral";
                    bg = ColNeutralFill;
                    bgHover = ColNeutralHover;
                    fg = ColTextMuted;
                    border = ColNeutralBorder;
                    borderHover = ColSapphireBorder;
                    break;
            }

            btn.AddToClassList(cssClass);
            btn.style.backgroundImage = StyleKeyword.None;
            btn.style.backgroundColor = bg;
            btn.style.color = fg;
            btn.style.height = height;
            btn.style.fontSize = variant == ButtonVariant.DarkNeutral ? 12 : 13;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Hidden;
            btn.style.paddingLeft = 14;
            btn.style.paddingRight = 14;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.marginBottom = 6;
            btn.style.borderTopWidth = 1;
            btn.style.borderBottomWidth = 1;
            btn.style.borderLeftWidth = 1;
            btn.style.borderRightWidth = 1;
            btn.style.borderTopColor = border;
            btn.style.borderBottomColor = border;
            btn.style.borderLeftColor = border;
            btn.style.borderRightColor = border;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;

            btn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                if (btn.ClassListContains("pd-has-art-bg"))
                {
                    btn.style.backgroundColor = Color.clear;
                    btn.style.unityBackgroundImageTintColor = new Color(1.08f, 1.06f, 1.0f, 1f);
                    return;
                }
                btn.style.backgroundColor = bgHover;
                btn.style.borderTopColor = borderHover;
                btn.style.borderBottomColor = borderHover;
                btn.style.borderLeftColor = borderHover;
                btn.style.borderRightColor = borderHover;
                if (variant == ButtonVariant.DarkNeutral) btn.style.color = ColTextPrimary;
            });
            btn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                if (btn.ClassListContains("pd-has-art-bg"))
                {
                    btn.style.backgroundColor = Color.clear;
                    btn.style.unityBackgroundImageTintColor = Color.white;
                    btn.style.color = fg;
                    return;
                }
                btn.style.backgroundColor = bg;
                btn.style.borderTopColor = border;
                btn.style.borderBottomColor = border;
                btn.style.borderLeftColor = border;
                btn.style.borderRightColor = border;
                btn.style.color = fg;
            });

            return btn;
        }

        private static void StyleDarkTextField(TextField field, Action onEnterSubmit = null)
        {
            if (field == null) return;
            field.AddToClassList("pd-input");
            field.style.flexDirection = FlexDirection.Column;
            field.style.marginBottom = 12;
            field.style.marginLeft = 0;
            field.style.marginRight = 0;
            field.style.color = ColTextPrimary;

            if (field.labelElement != null)
            {
                field.labelElement.style.color = ColTextMuted;
                field.labelElement.style.fontSize = 11;
                field.labelElement.style.letterSpacing = 1;
                field.labelElement.style.unityFontStyleAndWeight = FontStyle.Bold;
                field.labelElement.style.marginBottom = 5;
                field.labelElement.style.minWidth = 0;
                field.labelElement.style.paddingLeft = 2;
            }

            var inputBox = field.Q(className: "unity-base-text-field__input") ?? field.Q("unity-text-input");
            if (inputBox != null)
            {
                inputBox.style.backgroundColor = ColInputBg;
                inputBox.style.color = ColTextPrimary;
                inputBox.style.fontSize = 14;
                inputBox.style.minHeight = 38;
                inputBox.style.paddingLeft = 12;
                inputBox.style.paddingRight = 12;
                inputBox.style.paddingTop = 8;
                inputBox.style.paddingBottom = 8;
                inputBox.style.borderTopWidth = 1;
                inputBox.style.borderBottomWidth = 1;
                inputBox.style.borderLeftWidth = 1;
                inputBox.style.borderRightWidth = 1;
                inputBox.style.borderTopColor = ColInputBorderIdle;
                inputBox.style.borderBottomColor = ColInputBorderIdle;
                inputBox.style.borderLeftColor = ColInputBorderIdle;
                inputBox.style.borderRightColor = ColInputBorderIdle;
                inputBox.style.borderTopLeftRadius = 6;
                inputBox.style.borderTopRightRadius = 6;
                inputBox.style.borderBottomLeftRadius = 6;
                inputBox.style.borderBottomRightRadius = 6;
                inputBox.style.unityTextAlign = TextAnchor.MiddleLeft;
                inputBox.style.alignItems = Align.Center;
                inputBox.style.justifyContent = Justify.Center;

                AlignInnerTextFieldElements(inputBox, ColTextPrimary);

                field.RegisterCallback<FocusInEvent>(_ =>
                {
                    inputBox.style.borderTopColor = ColInputBorderFocus;
                    inputBox.style.borderBottomColor = ColInputBorderFocus;
                    inputBox.style.borderLeftColor = ColInputBorderFocus;
                    inputBox.style.borderRightColor = ColInputBorderFocus;
                    foreach (var te in inputBox.Query<TextElement>().ToList())
                        te.style.color = ColTextPrimary;
                });
                field.RegisterCallback<FocusOutEvent>(_ =>
                {
                    inputBox.style.borderTopColor = ColInputBorderIdle;
                    inputBox.style.borderBottomColor = ColInputBorderIdle;
                    inputBox.style.borderLeftColor = ColInputBorderIdle;
                    inputBox.style.borderRightColor = ColInputBorderIdle;
                });
            }

            if (onEnterSubmit != null)
            {
                field.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                    {
                        evt.StopPropagation();
                        onEnterSubmit();
                    }
                });
            }
        }

        public const string PasswordMismatchMessage = LocalAccountDatabaseService.PasswordMismatchMessage;

        /// <summary>
        /// Aviso ao vivo no cadastro: mostra "não conferem" enquanto a confirmação difere e LIMPA o aviso
        /// (volta ao texto neutro) assim que as senhas batem — antes o erro de um envio anterior ficava preso.
        /// </summary>
        private void RefreshPasswordMatchHint()
        {
            if (!_isRegisterTabActive || _statusLabel == null || _passwordField == null || _confirmPasswordField == null) return;
            string pass = _passwordField.value ?? string.Empty;
            string confirm = _confirmPasswordField.value ?? string.Empty;
            bool showingMismatch = _statusLabel.text == PasswordMismatchMessage;
            if (confirm.Length > 0 && !string.Equals(pass, confirm, StringComparison.Ordinal))
            {
                _statusLabel.text = PasswordMismatchMessage;
                _statusLabel.style.color = new Color(1.0f, 0.56f, 0.48f, 1f);
            }
            else if (showingMismatch || (_statusLabel.text != null && _statusLabel.text.StartsWith("Senha muito curta", StringComparison.Ordinal) && pass.Length >= 4))
            {
                _statusLabel.style.color = ColTextMuted;
                _statusLabel.text = RegisterStatusHint;
            }
        }

        /// <summary>Ao sair de um campo do cadastro, mostra na hora o erro exato daquele campo.</summary>
        private void ValidateRegisterFieldOnBlur(bool emailField)
        {
            if (!_isRegisterTabActive || _statusLabel == null) return;
            string value = emailField ? _emailField?.value : _playerIdField?.value;
            if (string.IsNullOrWhiteSpace(value)) return;
            string err = emailField ? AccountInputRules.ValidateEmail(value) : AccountInputRules.ValidateUsername(value);
            if (err != null) ShowAuthStatus(err, ok: false);
            else if (_statusLabel.text == AccountInputRules.EmailInvalidMessage || _statusLabel.text == AccountInputRules.UsernameInvalidMessage)
            {
                _statusLabel.style.color = ColTextMuted;
                _statusLabel.text = RegisterStatusHint;
            }
        }

        private void TriggerAuthSubmit()
        {
            string user = _playerIdField != null ? _playerIdField.value : string.Empty;
            string pass = _passwordField != null ? _passwordField.value : string.Empty;
            string confirm = _confirmPasswordField != null ? _confirmPasswordField.value : pass;
            string email = _emailField != null ? _emailField.value : string.Empty;
            SubmitAuthAsync(user, pass, confirm, _isRegisterTabActive, email: email);
        }

        // =====================================================================
        // 1. TELA DE APRESENTAÇÃO & LOGIN / CRIAR CONTA
        // =====================================================================

        /// <summary>
        /// Centraliza na vertical o texto digitado, os pontos da senha e o placeholder
        /// no elemento interno do TextField (UITK alinha na baseline e o glifo fica baixo).
        /// </summary>
        private static void AlignInnerTextFieldElements(VisualElement inputBox, Color textColor, float? fontSize = null)
        {
            if (inputBox == null) return;
            foreach (var te in inputBox.Query<TextElement>().ToList())
            {
                te.style.color = textColor;
                te.style.unityTextAlign = TextAnchor.MiddleLeft;
                te.style.marginTop = 0;
                te.style.marginBottom = 0;
                te.style.paddingTop = 0;
                te.style.paddingBottom = 0;
                te.style.alignSelf = Align.Center;
                if (fontSize.HasValue)
                    te.style.fontSize = fontSize.Value;
            }
        }

        private VisualElement CreateArtworkLoginFieldRow(string iconKey, string labelText, out TextField field, bool isPassword, int maxLength, Action onEnterSubmit = null)
        {
            var wrapper = new VisualElement();
            wrapper.style.flexDirection = FlexDirection.Column;
            wrapper.style.marginBottom = 8;

            var lbl = new Label(labelText);
            lbl.style.color = ColTextMuted;
            lbl.style.fontSize = 10;
            lbl.style.letterSpacing = 1;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.marginBottom = 3;
            lbl.style.paddingLeft = 4;
            wrapper.Add(lbl);

            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.height = 44;
            bar.style.paddingLeft = 22;
            bar.style.paddingRight = isPassword ? 14 : 20;
            var barTex = _ui.LoadPanelArt("input_login_field_bar");
            if (barTex != null)
            {
                bar.style.backgroundImage = new StyleBackground(barTex);
                bar.style.backgroundColor = Color.clear;
                bar.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }
            else
            {
                bar.style.backgroundColor = new Color(0.045f, 0.075f, 0.145f, 0.96f);
            }

            var iconTex = _ui.LoadPanelArt(iconKey);
            if (iconTex != null)
            {
                var ic = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit };
                ic.style.width = 22;
                ic.style.height = 22;
                ic.style.marginRight = 8;
                ic.style.flexShrink = 0;
                bar.Add(ic);
            }

            field = new TextField { value = "", isPasswordField = isPassword, maxLength = maxLength };
            StyleDarkTextField(field, onEnterSubmit ?? TriggerAuthSubmit);
            field.AddToClassList("pd-login-art-field");
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            field.style.flexDirection = FlexDirection.Row;
            field.style.alignItems = Align.Center;
            field.style.justifyContent = Justify.FlexStart;
            field.style.marginTop = 0;
            field.style.marginBottom = 0;
            field.style.height = Length.Percent(100);
            field.style.minHeight = 0;
            // O rótulo visível é o Label externo (E-MAIL OU USUÁRIO / SENHA).
            // O label nativo do TextField, mesmo vazio, ocupava altura no layout em coluna
            // e empurrava o texto para baixo dentro da moldura de 44px.
            if (field.labelElement != null)
                field.labelElement.style.display = DisplayStyle.None;

            const float loginInputFontSize = 15f; // era 13; +~15%
            var inputBox = field.Q(className: "unity-base-text-field__input") ?? field.Q("unity-text-input");
            if (inputBox != null)
            {
                inputBox.style.fontSize = loginInputFontSize;
                inputBox.style.flexGrow = 1;
                inputBox.style.flexShrink = 1;
                inputBox.style.height = Length.Percent(100);
                inputBox.style.minHeight = 0;
                inputBox.style.paddingTop = 0;
                inputBox.style.paddingBottom = 0;
                inputBox.style.paddingLeft = 6;
                inputBox.style.paddingRight = 6;
                inputBox.style.unityTextAlign = TextAnchor.MiddleLeft;
                inputBox.style.alignItems = Align.Center;
                inputBox.style.justifyContent = Justify.Center;
                inputBox.style.overflow = Overflow.Hidden;
                if (barTex != null)
                {
                    inputBox.style.backgroundColor = Color.clear;
                    inputBox.style.borderTopWidth = 0;
                    inputBox.style.borderBottomWidth = 0;
                    inputBox.style.borderLeftWidth = 0;
                    inputBox.style.borderRightWidth = 0;
                }
                AlignInnerTextFieldElements(inputBox, ColTextPrimary, loginInputFontSize);
            }
            bar.Add(field);

            // Zoinho Sci-Fi elegante para revelar/ocultar a senha quando o jogador quiser!
            if (isPassword)
            {
                var targetField = field;
                var eyeOpenTex = _ui.LoadPanelArt("icon_eye_open");
                var eyeClosedTex = _ui.LoadPanelArt("icon_eye_closed");
                bool revealed = false;

                var eyeBtn = new Button();
                eyeBtn.name = "password_eye_toggle_btn";
                eyeBtn.tooltip = "Mostrar / Ocultar Senha";
                eyeBtn.AddToClassList("pd-has-art-bg");
                eyeBtn.style.width = 30;
                eyeBtn.style.height = 30;
                eyeBtn.style.flexShrink = 0;
                eyeBtn.style.marginLeft = 6;
                eyeBtn.style.paddingTop = 4;
                eyeBtn.style.paddingBottom = 4;
                eyeBtn.style.paddingLeft = 4;
                eyeBtn.style.paddingRight = 4;
                eyeBtn.style.alignItems = Align.Center;
                eyeBtn.style.justifyContent = Justify.Center;
                eyeBtn.style.backgroundImage = StyleKeyword.None;
                eyeBtn.style.backgroundColor = new Color(0.06f, 0.11f, 0.22f, 0.72f);
                eyeBtn.style.borderTopLeftRadius = 15;
                eyeBtn.style.borderTopRightRadius = 15;
                eyeBtn.style.borderBottomLeftRadius = 15;
                eyeBtn.style.borderBottomRightRadius = 15;
                eyeBtn.style.borderTopWidth = 1;
                eyeBtn.style.borderBottomWidth = 1;
                eyeBtn.style.borderLeftWidth = 1;
                eyeBtn.style.borderRightWidth = 1;
                eyeBtn.style.borderTopColor = new Color(0.36f, 0.74f, 0.94f, 0.45f);
                eyeBtn.style.borderBottomColor = new Color(0.36f, 0.74f, 0.94f, 0.45f);
                eyeBtn.style.borderLeftColor = new Color(0.36f, 0.74f, 0.94f, 0.45f);
                eyeBtn.style.borderRightColor = new Color(0.36f, 0.74f, 0.94f, 0.45f);

                Image eyeImg = null;
                if (eyeOpenTex != null && eyeClosedTex != null)
                {
                    eyeImg = new Image { image = eyeClosedTex, scaleMode = ScaleMode.ScaleToFit };
                    eyeImg.style.width = 20;
                    eyeImg.style.height = 20;
                    eyeImg.pickingMode = PickingMode.Ignore;
                    eyeBtn.Add(eyeImg);
                }
                else
                {
                    eyeBtn.text = "👁";
                    eyeBtn.style.fontSize = 13;
                    eyeBtn.style.color = ColCyanAccent;
                }

                void RefreshEyeVisual(bool hover)
                {
                    Color borderCol = revealed
                        ? ColCyanAccent
                        : (hover ? ColGoldBorder : new Color(0.36f, 0.74f, 0.94f, 0.42f));
                    eyeBtn.style.borderTopColor = borderCol;
                    eyeBtn.style.borderBottomColor = borderCol;
                    eyeBtn.style.borderLeftColor = borderCol;
                    eyeBtn.style.borderRightColor = borderCol;
                    eyeBtn.style.backgroundColor = revealed
                        ? new Color(0.10f, 0.24f, 0.38f, 0.90f)
                        : (hover ? new Color(0.11f, 0.18f, 0.32f, 0.88f) : new Color(0.06f, 0.11f, 0.22f, 0.72f));
                    if (eyeImg != null)
                        eyeImg.image = revealed ? eyeOpenTex : eyeClosedTex;
                }

                eyeBtn.clicked += () =>
                {
                    revealed = !revealed;
                    targetField.isPasswordField = !revealed;
                    RefreshEyeVisual(hover: true);
                };
                eyeBtn.RegisterCallback<MouseEnterEvent>(_ => RefreshEyeVisual(hover: true));
                eyeBtn.RegisterCallback<MouseLeaveEvent>(_ => RefreshEyeVisual(hover: false));
                RefreshEyeVisual(hover: false);
                bar.Add(eyeBtn);
            }

            wrapper.Add(bar);
            return wrapper;
        }

        private void ApplyLoginCardGlassFrame(VisualElement card)
        {
            if (card == null) return;
            var glassTex = _ui.LoadPanelArt("frame_login_glass_card");
            if (glassTex == null) return;
            card.style.backgroundImage = new StyleBackground(glassTex);
            card.style.backgroundColor = Color.clear;
            card.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            card.style.borderTopWidth = 0;
            card.style.borderBottomWidth = 0;
            card.style.borderLeftWidth = 0;
            card.style.borderRightWidth = 0;
            // Padding calibrado à área de vidro interna de frame_login_glass_card.png (nunca invade as bordas douradas!)
            card.style.paddingTop = 42;
            card.style.paddingBottom = 50;
            card.style.paddingLeft = 46;
            card.style.paddingRight = 46;
            card.style.alignItems = Align.Stretch;
            card.style.justifyContent = Justify.Center;
        }

        private void ApplyGoldPrimaryButtonArt(Button btn)
        {
            if (btn == null) return;
            var goldTex = _ui.LoadPanelArt("btn_login_gold_primary");
            if (goldTex == null) return;
            btn.AddToClassList("pd-has-art-bg");
            btn.style.backgroundImage = new StyleBackground(goldTex);
            btn.style.backgroundColor = Color.clear;
            btn.style.unityBackgroundImageTintColor = Color.white;
            btn.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            btn.style.borderTopWidth = 0;
            btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0;
            btn.style.borderRightWidth = 0;
            btn.style.height = 46;
            btn.style.fontSize = 12.5f;
            btn.style.paddingLeft = 36;
            btn.style.paddingRight = 36;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Hidden;
            btn.style.color = ColGoldTextDark;
        }

        private string ResolveLoginBackdropKey()
        {
            return _ui.LoadPanelArt("bg_login_presentation_keyart") != null
                ? "bg_login_presentation_keyart"
                : "bg_login_title";
        }

        private VisualElement CreateOrnateAutoLoginCheckbox()
        {
            var row = new VisualElement();
            row.name = "auto_login_remember_row";
            row.AddToClassList("pd-auto-login-row");
            row.focusable = true;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 2;
            row.style.marginBottom = 10;
            row.style.paddingTop = 8;
            row.style.paddingBottom = 8;
            row.style.paddingLeft = 10;
            row.style.paddingRight = 12;
            row.style.backgroundColor = new Color(0.024f, 0.042f, 0.088f, 0.96f);
            row.style.borderTopWidth = 1;
            row.style.borderBottomWidth = 1;
            row.style.borderLeftWidth = 1;
            row.style.borderRightWidth = 1;
            row.style.borderTopLeftRadius = 6;
            row.style.borderTopRightRadius = 6;
            row.style.borderBottomLeftRadius = 6;
            row.style.borderBottomRightRadius = 6;

            var box = new VisualElement();
            box.name = "auto_login_remember_check";
            box.AddToClassList("pd-ornate-check");
            box.style.width = 22;
            box.style.height = 22;
            box.style.marginRight = 12;
            box.style.justifyContent = Justify.Center;
            box.style.alignItems = Align.Center;
            box.style.borderTopWidth = 1.5f;
            box.style.borderBottomWidth = 1.5f;
            box.style.borderLeftWidth = 1.5f;
            box.style.borderRightWidth = 1.5f;
            box.style.borderTopLeftRadius = 4;
            box.style.borderTopRightRadius = 4;
            box.style.borderBottomLeftRadius = 4;
            box.style.borderBottomRightRadius = 4;
            box.style.backgroundColor = ColInputBg;

            var mark = new Label("✦");
            mark.name = "auto_login_remember_mark";
            mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            mark.style.fontSize = 13;
            mark.style.unityFontStyleAndWeight = FontStyle.Bold;
            mark.style.color = ColGoldTextDark;
            mark.style.display = DisplayStyle.None;
            box.Add(mark);

            var label = new Label("Conectar automaticamente (30 dias)");
            label.name = "auto_login_remember_label";
            label.style.color = ColTextMuted;
            label.style.fontSize = 13;
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;

            row.Add(box);
            row.Add(label);

            _autoLoginRow = row;
            _autoLoginCheckBox = box;
            _autoLoginCheckMark = mark;
            _autoLoginLabel = label;

            row.RegisterCallback<ClickEvent>(_ => SetAutoLoginRememberChecked(!_autoLoginRememberChecked));
            row.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Space || evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    SetAutoLoginRememberChecked(!_autoLoginRememberChecked);
                    evt.StopPropagation();
                }
            });
            row.RegisterCallback<MouseEnterEvent>(_ => ApplyAutoLoginRowChrome(hovered: true));
            row.RegisterCallback<MouseLeaveEvent>(_ => ApplyAutoLoginRowChrome(hovered: false));

            SetAutoLoginRememberChecked(false);
            return row;
        }

        private void SetAutoLoginRememberChecked(bool checkedOn)
        {
            _autoLoginRememberChecked = checkedOn;
            if (_autoLoginCheckMark != null)
                _autoLoginCheckMark.style.display = checkedOn ? DisplayStyle.Flex : DisplayStyle.None;
            if (_autoLoginLabel != null)
                _autoLoginLabel.style.color = checkedOn ? ColGoldTitle : ColTextMuted;
            if (_autoLoginCheckBox != null)
                _autoLoginCheckBox.style.backgroundColor = checkedOn ? ColGoldFill : ColInputBg;
            ApplyAutoLoginRowChrome(hovered: false);
        }

        private void ApplyAutoLoginRowChrome(bool hovered)
        {
            Color border = _autoLoginRememberChecked
                ? (hovered ? new Color(1f, 0.94f, 0.72f, 1f) : ColGoldBorder)
                : (hovered ? ColCyanAccent : ColInputBorderIdle);
            Color boxBorder = _autoLoginRememberChecked ? new Color(1f, 0.94f, 0.72f, 1f) : border;
            ApplyBorderColor(_autoLoginRow, border);
            ApplyBorderColor(_autoLoginCheckBox, boxBorder);
        }

        private static void ApplyBorderColor(VisualElement element, Color color)
        {
            if (element == null) return;
            element.style.borderTopColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
            element.style.borderRightColor = color;
        }

        private void BuildLoginPanel()
        {
            var container = CreateFullscreenBackdrop(_ui, ResolveLoginBackdropKey(), Align.FlexStart, leftPercent: 5f, dimFullBackdrop: false);
            _loginBackdropElement = container;
            var card = CreateFrontendCard(456f);
            ApplyLoginCardGlassFrame(card);

            var logoTex = _ui.LoadPanelArt("logo_planet_discover_title");
            if (logoTex != null)
            {
                var logoImg = new Image { image = logoTex, scaleMode = ScaleMode.ScaleToFit };
                logoImg.style.height = 90;
                logoImg.style.width = Length.Percent(94);
                logoImg.style.alignSelf = Align.Center;
                logoImg.style.marginBottom = 2;
                card.Add(logoImg);
            }
            else
            {
                var kicker = new Label("✦ CRÔNICAS DO ÉTER PARTIDO ✦");
                kicker.style.fontSize = 11;
                kicker.style.letterSpacing = 2;
                kicker.style.color = ColCyanAccent;
                kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
                kicker.style.marginBottom = 4;
                card.Add(kicker);

                var logoTitle = new Label("PLANET DISCOVER");
                logoTitle.AddToClassList("pd-title");
                logoTitle.style.fontSize = 32;
                logoTitle.style.color = ColGoldTitle;
                logoTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                logoTitle.style.marginBottom = 2;
                card.Add(logoTitle);

                var sub = new Label("Acesso à Conta · Progresso salvo no BD exclusivo do seu Login");
                sub.style.fontSize = 12;
                sub.style.color = ColTextMuted;
                card.Add(sub);
            }

            card.Add(CreateGoldDivider());

            _loginFormGroup = new VisualElement();
            _loginFormGroup.name = "login_form_group";

            var tabsRow = new VisualElement();
            tabsRow.style.flexDirection = FlexDirection.Row;
            tabsRow.style.justifyContent = Justify.SpaceBetween;
            tabsRow.style.marginBottom = 16;

            _tabLoginBtn = new Button(() => SetAuthMode(false)) { text = "ENTRAR" };
            _tabLoginBtn.style.width = Length.Percent(48.5f);
            tabsRow.Add(_tabLoginBtn);

            _tabRegisterBtn = new Button(() => SetAuthMode(true)) { text = "CRIAR CONTA" };
            _tabRegisterBtn.style.width = Length.Percent(48.5f);
            tabsRow.Add(_tabRegisterBtn);
            _loginFormGroup.Add(tabsRow);

            var emailRow = CreateArtworkLoginFieldRow("icon_login_user", "E-MAIL", out _emailField, isPassword: false, maxLength: AccountInputRules.EmailMaxLength);
            emailRow.name = "email_row";
            emailRow.style.display = DisplayStyle.None;
            _loginFormGroup.Add(emailRow);
            var userRow = CreateArtworkLoginFieldRow("icon_login_user", LoginIdentifierLabel, out _playerIdField, isPassword: false, maxLength: AccountInputRules.EmailMaxLength);
            userRow.name = "user_row";
            _playerIdLabel = userRow.Q<Label>();
            _loginFormGroup.Add(userRow);
            _emailField.RegisterCallback<FocusOutEvent>(_ => ValidateRegisterFieldOnBlur(emailField: true));
            _playerIdField.RegisterCallback<FocusOutEvent>(_ => ValidateRegisterFieldOnBlur(emailField: false));
            _loginFormGroup.Add(CreateArtworkLoginFieldRow("icon_login_lock", "SENHA", out _passwordField, isPassword: true, maxLength: 32));
            var confirmRow = CreateArtworkLoginFieldRow("icon_login_lock", "CONFIRMAR SENHA", out _confirmPasswordField, isPassword: true, maxLength: 32);
            confirmRow.name = "confirm_password_row";
            _loginFormGroup.Add(confirmRow);

            _loginFormGroup.Add(CreateOrnateAutoLoginCheckbox());

            _statusLabel = CreateStatusBanner(LoginStatusHint);
            _loginFormGroup.Add(_statusLabel);
            _passwordField.RegisterValueChangedCallback(_ => RefreshPasswordMatchHint());
            _confirmPasswordField.RegisterValueChangedCallback(_ => RefreshPasswordMatchHint());

            _submitAuthBtn = CreateStyledButton("ENTRAR NO JOGO  ▸", ButtonVariant.GoldPrimary, TriggerAuthSubmit, height: 48f);
            ApplyGoldPrimaryButtonArt(_submitAuthBtn);
            _loginFormGroup.Add(_submitAuthBtn);

            var quitBtn = CreateStyledButton("SAIR DO JOGO", ButtonVariant.DarkNeutral, GameSettingsManager.QuitGameSafely, height: 36f);
            quitBtn.style.marginBottom = 0;
            _loginFormGroup.Add(quitBtn);

            _loginWhiteboxBtn = CreateStyledButton("🧪 [DEV] ARENA DE TESTES (CENÁRIO BRANCO)", ButtonVariant.SapphireAction, () =>
            {
                _ui.CloseAll();
                OnEnterWhiteboxTestArenaClicked?.Invoke();
            }, height: 36f);
            _loginWhiteboxBtn.style.marginTop = 10;
            _loginWhiteboxBtn.style.marginBottom = 0;
            DevModeController.ApplyDevVisibility(_loginWhiteboxBtn);
            _loginFormGroup.Add(_loginWhiteboxBtn);
            card.Add(_loginFormGroup);

            _loginConnectingGroup = new VisualElement();
            _loginConnectingGroup.name = "login_connecting_group";
            _loginConnectingGroup.style.display = DisplayStyle.None;
            _connectingStatusLabel = CreateStatusBanner("Conectando…");
            _connectingStatusLabel.name = "login_connecting_status";
            _connectingStatusLabel.style.color = ColCyanAccent;
            _connectingStatusLabel.style.fontSize = 14;
            _connectingStatusLabel.style.marginTop = 8;
            _connectingStatusLabel.style.marginBottom = 14;
            _connectingSpinner = new VisualElement();
            _connectingSpinner.name = "login_connecting_spinner";
            _connectingSpinner.pickingMode = PickingMode.Ignore;
            _connectingSpinner.style.width = 34;
            _connectingSpinner.style.height = 34;
            _connectingSpinner.style.alignSelf = Align.Center;
            _connectingSpinner.style.marginTop = 4;
            _connectingSpinner.style.marginBottom = 6;
            _connectingSpinner.style.borderTopLeftRadius = 17;
            _connectingSpinner.style.borderTopRightRadius = 17;
            _connectingSpinner.style.borderBottomLeftRadius = 17;
            _connectingSpinner.style.borderBottomRightRadius = 17;
            _connectingSpinner.style.borderTopWidth = 3;
            _connectingSpinner.style.borderRightWidth = 3;
            _connectingSpinner.style.borderBottomWidth = 3;
            _connectingSpinner.style.borderLeftWidth = 3;
            var ringDim = new Color(ColCyanAccent.r, ColCyanAccent.g, ColCyanAccent.b, 0.18f);
            _connectingSpinner.style.borderTopColor = ColCyanAccent;
            _connectingSpinner.style.borderRightColor = new Color(ColCyanAccent.r, ColCyanAccent.g, ColCyanAccent.b, 0.55f);
            _connectingSpinner.style.borderBottomColor = ringDim;
            _connectingSpinner.style.borderLeftColor = ringDim;
            _connectingSpinner.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50), 0);
            _loginConnectingGroup.Add(_connectingSpinner);
            _loginConnectingGroup.Add(_connectingStatusLabel);
            _switchAccountBtn = CreateStyledButton("TROCAR CONTA", ButtonVariant.DarkNeutral, CancelPersistentAutoLogin, height: 36f);
            _switchAccountBtn.name = "login_switch_account_btn";
            _switchAccountBtn.style.marginBottom = 0;
            _loginConnectingGroup.Add(_switchAccountBtn);
            card.Add(_loginConnectingGroup);

            container.Add(card);
            _ui.RegisterPanel(ExclusivePanelId.Login, container);

            SetAuthMode(registerMode: !AccountDb.AccountExists("kael") && !HasAnyLocalAccount());
        }

        private bool HasAnyLocalAccount()
        {
            if (AccountDb == null) return false;
            string dbPath = System.IO.Path.Combine(AccountDb.DatabaseRootDirectory, LocalAccountDatabaseService.AccountsDbFileName);
            return System.IO.File.Exists(dbPath);
        }

        // =====================================================================
        // 2. MENU PRINCIPAL
        // =====================================================================

        private void BuildMainMenuPanel()
        {
            var container = CreateFullscreenBackdrop(_ui, ResolveLoginBackdropKey(), Align.FlexStart, leftPercent: 5f, dimFullBackdrop: false);
            _mainMenuBackdropElement = container;
            var card = CreateFrontendCard(456f);
            ApplyLoginCardGlassFrame(card);

            var kicker = new Label($"✦ {BackendEndpointConfig.GetBuildPlatformLabel().ToUpperInvariant()}  ·  v{BackendEndpointConfig.CurrentClientVersion}");
            kicker.style.fontSize = 10;
            kicker.style.letterSpacing = 1.4f;
            kicker.style.color = ColCyanAccent;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.marginBottom = 4;
            kicker.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(kicker);

            var logoTex = _ui.LoadPanelArt("logo_planet_discover_title");
            if (logoTex != null)
            {
                var logoImg = new Image { image = logoTex, scaleMode = ScaleMode.ScaleToFit };
                logoImg.style.height = 94;
                logoImg.style.width = Length.Percent(94);
                logoImg.style.alignSelf = Align.Center;
                logoImg.style.marginBottom = 2;
                card.Add(logoImg);
            }
            else
            {
                var title = new Label("PLANETS DISCOVER");
                title.AddToClassList("pd-title");
                title.style.fontSize = 26;
                title.style.color = ColGoldTitle;
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.unityTextAlign = TextAnchor.MiddleCenter;
                card.Add(title);
            }

            var div = CreateGoldDivider();
            div.style.marginTop = 6;
            div.style.marginBottom = 10;
            card.Add(div);

            _menuAccountBadgeLabel = CreateStatusBanner("CONTA: —");
            _menuAccountBadgeLabel.style.color = ColTextPrimary;
            card.Add(_menuAccountBadgeLabel);

            _continueJourneyBtn = CreateStyledButton("CONTINUAR JORNADA  ▸", ButtonVariant.GoldPrimary, () =>
            {
                _ui.CloseAll();
                OnContinueGameClicked?.Invoke();
            }, height: 46f);
            ApplyGoldPrimaryButtonArt(_continueJourneyBtn);
            _continueJourneyBtn.style.marginBottom = 8;
            card.Add(_continueJourneyBtn);

            card.Add(CreateStyledButton("NOVO JOGO (HISTÓRIA)", ButtonVariant.SapphireAction, () =>
            {
                OnNewGameClicked?.Invoke();
                _ui.OpenExclusive(ExclusivePanelId.HeroCreation);
            }, height: 35f));

            _menuWhiteboxBtn = CreateStyledButton("🧪 [DEV] ARENA DE TESTES (CENÁRIO BRANCO)", ButtonVariant.SapphireAction, () =>
            {
                _ui.CloseAll();
                OnEnterWhiteboxTestArenaClicked?.Invoke();
            }, height: 32f);
            DevModeController.ApplyDevVisibility(_menuWhiteboxBtn);
            card.Add(_menuWhiteboxBtn);

            card.Add(CreateStyledButton("CONFIGURAÇÕES", ButtonVariant.DarkNeutral, () => OnOpenSettingsClicked?.Invoke(), height: 32f));
            card.Add(CreateStyledButton("TROCAR CONTA / LOGOUT", ButtonVariant.DarkNeutral, RequestLogout, height: 32f));

            var exitBtn = CreateStyledButton("SAIR DO JOGO", ButtonVariant.DarkNeutral, GameSettingsManager.QuitGameSafely, height: 32f);
            exitBtn.style.marginBottom = 0;
            card.Add(exitBtn);

            container.Add(card);
            _mainMenuContainer = container;
            _ui.RegisterPanel(ExclusivePanelId.MainMenu, container);
        }

        // =====================================================================
        // 3. CRIAÇÃO DO PORTADOR DE ANU (RESPONSIVA + CONTRASTE PERFEITO)
        // =====================================================================

        private void BuildHeroCreationPanel()
        {
            var container = CreateFullscreenBackdrop(_ui, ResolveLoginBackdropKey(), Align.Center, leftPercent: 0f, dimFullBackdrop: true);
            var card = CreateFrontendCard(780f);

            var kicker = new Label("✦ INÍCIO DA CAMPANHA ✦");
            kicker.style.fontSize = 11;
            kicker.style.letterSpacing = 2;
            kicker.style.color = ColCyanAccent;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.marginBottom = 4;
            card.Add(kicker);

            var title = new Label("CRIAÇÃO DO PORTADOR DE ANU");
            title.AddToClassList("pd-title");
            title.style.fontSize = 26;
            title.style.color = ColGoldTitle;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 2;
            card.Add(title);

            var sub = new Label("Escolha sua linhagem real e nome antes de iniciar o Prólogo e a queda na Fase 1 (Khar-Dûn).");
            sub.style.fontSize = 13;
            sub.style.color = ColTextMuted;
            sub.style.whiteSpace = WhiteSpace.Normal;
            card.Add(sub);

            card.Add(CreateGoldDivider());

            var choicesRow = new VisualElement();
            choicesRow.style.flexDirection = FlexDirection.Row;
            choicesRow.style.justifyContent = Justify.SpaceBetween;
            choicesRow.style.marginBottom = 16;

            _princeCard = BuildHeroArchetypeCard(
                "★ PRÍNCIPE DE ANU",
                "Linhagem Solar • Tranças Zero-G • Lâmina Imperial",
                CharacterPortraitCatalog.AssetNameForPortraitId(CharacterPortraitCatalog.DefaultMalePortraitId),
                () => SelectHeroGender(false));
            _princessCard = BuildHeroArchetypeCard(
                "★ PRINCESA DE ANU",
                "Linhagem Astral • Tranças Zero-G • Lâmina Celestial",
                CharacterPortraitCatalog.AssetNameForPortraitId(CharacterPortraitCatalog.DefaultFemalePortraitId),
                () => SelectHeroGender(true),
                smileOverlayPortraitKey: "hero_female_smiling",
                onSmileOverlayCreated: overlay => _princessSmileOverlay = overlay);
            _princePortraitFrame = _princeCard != null ? _princeCard.Q<VisualElement>(CharacterPortraitView.FrameObjectName) : null;
            _princessPortraitFrame = _princessCard != null ? _princessCard.Q<VisualElement>(CharacterPortraitView.FrameObjectName) : null;

            choicesRow.Add(_princeCard);
            choicesRow.Add(_princessCard);
            card.Add(choicesRow);

            var pickRow = new VisualElement();
            pickRow.style.flexDirection = FlexDirection.Row;
            pickRow.style.justifyContent = Justify.Center;
            pickRow.style.marginBottom = 12;
            var pickBtn = CreateStyledButton("✦  ESCOLHER RETRATO", ButtonVariant.SapphireAction, OpenPortraitPicker, height: 38f);
            pickBtn.style.width = Length.Percent(64);
            pickBtn.style.marginBottom = 0;
            pickRow.Add(pickBtn);
            card.Add(pickRow);

            _heroNameField = new TextField("NOME DO HERÓI") { value = "Kael", maxLength = 24 };
            StyleDarkTextField(_heroNameField, ConfirmHeroCreationAndStartPrologue);
            card.Add(_heroNameField);

            var actionsRow = new VisualElement();
            actionsRow.style.flexDirection = FlexDirection.Row;
            actionsRow.style.justifyContent = Justify.SpaceBetween;
            actionsRow.style.marginTop = 8;

            var backBtn = CreateStyledButton("◂  VOLTAR AO MENU", ButtonVariant.DarkNeutral, () => _ui.OpenExclusive(ExclusivePanelId.MainMenu), height: 42f);
            backBtn.style.width = Length.Percent(34);
            backBtn.style.marginBottom = 0;
            actionsRow.Add(backBtn);

            var confirmBtn = CreateStyledButton("INICIAR PRÓLOGO  ▸", ButtonVariant.GoldPrimary, ConfirmHeroCreationAndStartPrologue, height: 42f);
            confirmBtn.style.width = Length.Percent(63);
            confirmBtn.style.marginBottom = 0;
            actionsRow.Add(confirmBtn);

            card.Add(actionsRow);
            container.Add(card);
            _ui.RegisterPanel(ExclusivePanelId.HeroCreation, container);
            RefreshHeroCreationSelectionVisuals();
        }

        private void ConfirmHeroCreationAndStartPrologue()
        {
            string chosenName = CreatedHeroName;
            bool isFemale = _selectedHeroFemale;
            OnHeroCreationConfirmed?.Invoke(chosenName, isFemale);
            OpenPrologueSequence();
        }

        private void OpenPortraitPicker()
        {
            if (_ui == null) return;
            _ui.EnsureInitialized();
            CharacterPortraitPicker.Show(_ui.Root, SelectedPortraitId, id =>
            {
                _selectedPortraitId = id;
                RefreshHeroCreationSelectionVisuals();
            }, _selectedHeroFemale);
        }

        private VisualElement BuildHeroArchetypeCard(
            string titleText,
            string subtitleText,
            string portraitKey,
            Action onSelect,
            string smileOverlayPortraitKey = null,
            Action<VisualElement> onSmileOverlayCreated = null)
        {
            var btn = new Button(onSelect);
            btn.style.backgroundImage = StyleKeyword.None;
            btn.style.width = Length.Percent(48.5f);
            btn.style.paddingTop = 14;
            btn.style.paddingBottom = 14;
            btn.style.paddingLeft = 14;
            btn.style.paddingRight = 14;
            btn.style.flexDirection = FlexDirection.Column;
            btn.style.alignItems = Align.Center;
            btn.style.borderTopLeftRadius = 10;
            btn.style.borderTopRightRadius = 10;
            btn.style.borderBottomLeftRadius = 10;
            btn.style.borderBottomRightRadius = 10;

            var portraitFrame = new VisualElement();
            portraitFrame.name = string.IsNullOrEmpty(smileOverlayPortraitKey)
                ? "prince_portrait_frame"
                : "princess_portrait_frame";
            portraitFrame.style.position = Position.Relative;
            portraitFrame.style.overflow = Overflow.Hidden;
            portraitFrame.style.width = 164;
            portraitFrame.style.height = 164;
            portraitFrame.style.marginBottom = 10;
            portraitFrame.style.borderTopLeftRadius = 8;
            portraitFrame.style.borderTopRightRadius = 8;
            portraitFrame.style.borderBottomLeftRadius = 8;
            portraitFrame.style.borderBottomRightRadius = 8;
            portraitFrame.style.borderTopWidth = 1;
            portraitFrame.style.borderBottomWidth = 1;
            portraitFrame.style.borderLeftWidth = 1;
            portraitFrame.style.borderRightWidth = 1;
            portraitFrame.style.borderTopColor = new Color(0.84f, 0.70f, 0.33f, 0.55f);
            portraitFrame.style.borderBottomColor = new Color(0.84f, 0.70f, 0.33f, 0.55f);
            portraitFrame.style.borderLeftColor = new Color(0.84f, 0.70f, 0.33f, 0.55f);
            portraitFrame.style.borderRightColor = new Color(0.84f, 0.70f, 0.33f, 0.55f);
            portraitFrame.style.backgroundColor = new Color(0.04f, 0.06f, 0.12f, 1.0f);

            var framed = CharacterPortraitView.CreateFramedUitk(164, CharacterPortraitView.LoadTexture(portraitKey));
            framed.pickingMode = PickingMode.Ignore;
            portraitFrame.Add(framed);

            if (!string.IsNullOrEmpty(smileOverlayPortraitKey))
            {
                // Overlay conservado só para o verificador da Princesa (opacidade 0↔1). Sem a arte antiga por cima do retrato novo.
                var smileOverlay = new VisualElement();
                smileOverlay.name = "princess_smile_overlay";
                smileOverlay.pickingMode = PickingMode.Ignore;
                smileOverlay.style.position = Position.Absolute;
                smileOverlay.style.left = 0;
                smileOverlay.style.top = 0;
                smileOverlay.style.right = 0;
                smileOverlay.style.bottom = 0;
                smileOverlay.style.opacity = 0f;
                smileOverlay.style.backgroundColor = new Color(0.98f, 0.86f, 0.40f, 0.0f);
                smileOverlay.style.transitionProperty = new List<StylePropertyName>
                {
                    new StylePropertyName("opacity")
                };
                smileOverlay.style.transitionDuration = new List<TimeValue>
                {
                    new TimeValue(0.45f, TimeUnit.Second)
                };
                smileOverlay.style.transitionTimingFunction = new List<EasingFunction>
                {
                    new EasingFunction(EasingMode.EaseInOut)
                };
                portraitFrame.Add(smileOverlay);
                onSmileOverlayCreated?.Invoke(smileOverlay);
            }
            btn.Add(portraitFrame);

            var lbl = new Label(titleText);
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.fontSize = 15;
            lbl.style.color = ColGoldTitle;
            lbl.style.marginBottom = 4;
            btn.Add(lbl);

            var sub = new Label(subtitleText);
            sub.style.fontSize = 12;
            sub.style.color = ColTextMuted;
            sub.style.whiteSpace = WhiteSpace.Normal;
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.Add(sub);

            return btn;
        }

        private void RefreshHeroCreationSelectionVisuals()
        {
            ApplyCardSelectedBorder(_princeCard, !_selectedHeroFemale);
            ApplyCardSelectedBorder(_princessCard, _selectedHeroFemale);

            // Efeito exclusivo da Protagonista Feminina: FadeIn suave (0 -> 1 em 0.45s EaseInOut)
            // de Sério para Sorrindo ao selecionar; volta suavemente a Sério (0) ao selecionar o Príncipe.
            if (_princessSmileOverlay != null)
            {
                _princessSmileOverlay.style.opacity = _selectedHeroFemale ? 1f : 0f;
            }

            // Carta selecionada mostra o retrato escolhido; a outra fica no padrão da linhagem.
            var picked = CharacterPortraitView.LoadPlayerTexture(SelectedPortraitId, _selectedHeroFemale);
            var maleDefault = CharacterPortraitView.LoadPlayerTexture(CharacterPortraitCatalog.DefaultMalePortraitId, false);
            var femaleDefault = CharacterPortraitView.LoadPlayerTexture(CharacterPortraitCatalog.DefaultFemalePortraitId, true);
            CharacterPortraitView.SetUitkPhoto(_princePortraitFrame, _selectedHeroFemale ? maleDefault : picked);
            CharacterPortraitView.SetUitkPhoto(_princessPortraitFrame, _selectedHeroFemale ? picked : femaleDefault);
        }

        private static void ApplyCardSelectedBorder(VisualElement card, bool selected)
        {
            if (card == null) return;
            Color border = selected ? ColGoldFill : ColNeutralBorder;
            float width = selected ? 2.5f : 1f;
            card.style.borderTopColor = selected ? ColCyanAccent : border;
            card.style.borderBottomColor = border;
            card.style.borderLeftColor = border;
            card.style.borderRightColor = border;
            card.style.borderTopWidth = width;
            card.style.borderBottomWidth = width;
            card.style.borderLeftWidth = width;
            card.style.borderRightWidth = width;
            card.style.backgroundColor = selected ? new Color(0.085f, 0.145f, 0.255f, 0.96f) : ColCardSubBg;
        }

        // =====================================================================
        // 4. PRÓLOGO CINEMATOGRÁFICO
        // =====================================================================

        private void BuildProloguePanel()
        {
            string prologueBg = _ui.LoadPanelArt("loading_prologue_anu") != null
                ? "loading_prologue_anu"
                : ResolveLoginBackdropKey();
            var container = CreateFullscreenBackdrop(_ui, prologueBg, Align.Center, leftPercent: 0f, dimFullBackdrop: true);
            var card = CreateFrontendCard(760f);

            _prologueStepLabel = new Label("PRÓLOGO · 1 / 3");
            _prologueStepLabel.style.fontSize = 12;
            _prologueStepLabel.style.letterSpacing = 1.5f;
            _prologueStepLabel.style.color = ColCyanAccent;
            _prologueStepLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _prologueStepLabel.style.marginBottom = 6;
            card.Add(_prologueStepLabel);

            _prologueTitleLabel = new Label(PrologueBeats[0].Title);
            _prologueTitleLabel.AddToClassList("pd-title");
            _prologueTitleLabel.style.fontSize = 24;
            _prologueTitleLabel.style.color = ColGoldTitle;
            _prologueTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.Add(_prologueTitleLabel);

            card.Add(CreateGoldDivider());

            _prologueBodyLabel = new Label(PrologueBeats[0].Body);
            _prologueBodyLabel.style.backgroundColor = ColCardSubBg;
            _prologueBodyLabel.style.color = ColTextPrimary;
            _prologueBodyLabel.style.fontSize = 15;
            _prologueBodyLabel.style.whiteSpace = WhiteSpace.Normal;
            _prologueBodyLabel.style.minHeight = 148;
            _prologueBodyLabel.style.paddingTop = 16;
            _prologueBodyLabel.style.paddingBottom = 16;
            _prologueBodyLabel.style.paddingLeft = 18;
            _prologueBodyLabel.style.paddingRight = 18;
            _prologueBodyLabel.style.marginBottom = 16;
            _prologueBodyLabel.style.borderTopWidth = 1;
            _prologueBodyLabel.style.borderBottomWidth = 1;
            _prologueBodyLabel.style.borderLeftWidth = 1;
            _prologueBodyLabel.style.borderRightWidth = 1;
            _prologueBodyLabel.style.borderTopColor = ColNeutralBorder;
            _prologueBodyLabel.style.borderBottomColor = ColNeutralBorder;
            _prologueBodyLabel.style.borderLeftColor = ColNeutralBorder;
            _prologueBodyLabel.style.borderRightColor = ColNeutralBorder;
            _prologueBodyLabel.style.borderTopLeftRadius = 8;
            _prologueBodyLabel.style.borderTopRightRadius = 8;
            _prologueBodyLabel.style.borderBottomLeftRadius = 8;
            _prologueBodyLabel.style.borderBottomRightRadius = 8;
            card.Add(_prologueBodyLabel);

            var roadmap = CreateStatusBanner("ROTA DA CAMPANHA:   PRÓLOGO  ▸  FASE 1: KHAR-DÛN  ▸  NAVE-MÃE  ▸  CONQUISTA DO 1º PLANETA");
            roadmap.style.color = ColTextMuted;
            card.Add(roadmap);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginTop = 4;

            var skipBtn = CreateStyledButton("PULAR PRÓLOGO  ▸  FASE 1", ButtonVariant.DarkNeutral, () =>
            {
                VoiceLineService.Instance?.Stop();
                _ui.CloseAll();
                OnPrologueFinishedStartChapter01?.Invoke();
            }, height: 42f);
            skipBtn.style.width = Length.Percent(37);
            skipBtn.style.marginBottom = 0;
            row.Add(skipBtn);

            _prologueAdvanceBtn = CreateStyledButton("CONTINUAR  ▸", ButtonVariant.GoldPrimary, () =>
            {
                if (_prologueBeatIndex < PrologueBeats.Length - 1)
                {
                    _prologueBeatIndex++;
                    RefreshPrologueBeat();
                }
                else
                {
                    VoiceLineService.Instance?.Stop();
                    _ui.CloseAll();
                    OnPrologueFinishedStartChapter01?.Invoke();
                }
            }, height: 42f);
            _prologueAdvanceBtn.style.width = Length.Percent(60);
            _prologueAdvanceBtn.style.marginBottom = 0;
            row.Add(_prologueAdvanceBtn);

            card.Add(row);
            container.Add(card);
            _ui.RegisterPanel(ExclusivePanelId.PrologueIntro, container);
        }

        private void RefreshPrologueBeat()
        {
            int idx = Mathf.Clamp(_prologueBeatIndex, 0, PrologueBeats.Length - 1);
            if (_prologueStepLabel != null)
                _prologueStepLabel.text = $"PRÓLOGO · {idx + 1} / {PrologueBeats.Length}  ·  PORTADOR: {CreatedHeroName.ToUpperInvariant()}";
            if (_prologueTitleLabel != null)
                _prologueTitleLabel.text = PrologueBeats[idx].Title;
            if (_prologueBodyLabel != null)
                _prologueBodyLabel.text = PrologueBeats[idx].Body;
            if (_prologueAdvanceBtn != null)
                _prologueAdvanceBtn.text = idx >= PrologueBeats.Length - 1
                    ? "INICIAR FASE 1 — KHAR-DÛN  ▸"
                    : "CONTINUAR  ▸";

            if (Application.isPlaying)
            {
                VoiceLineService.EnsureGlobal()?.PlayLine("narrator", PrologueBeats[idx].Body, $"prologue_beat_{idx + 1}");
            }
        }
    }
}
