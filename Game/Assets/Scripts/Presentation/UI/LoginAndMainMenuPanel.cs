using System;
using PlanetDiscover.Core.Security;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel 1 (Tela de Login / Senha / Key de Ativação Criptografada / VPS) + Painel 2 (Menu Principal Clean) em UI Toolkit (USS/CSS).
    /// Consome automaticamente bg_login_title.png, frame_panel_main.png e btn_primary_9slice.png quando presentes.
    /// </summary>
    public sealed class LoginAndMainMenuPanel : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private TextField _playerIdField;
        private TextField _passwordField;
        private TextField _activationKeyField;
        private TextField _displayNameField;
        private Label _statusLabel;

        public ActivationKeyAuthority AuthAuthority { get; } = new ActivationKeyAuthority();
        public string CurrentPlayerId => _playerIdField != null ? _playerIdField.value : "player_01";
        public string CurrentDisplayName => _displayNameField != null ? _displayNameField.value : "Kael";
        public string CurrentActivationKey => _activationKeyField != null ? _activationKeyField.value : string.Empty;
        public string ActiveSessionToken { get; private set; }

        public event Action<string, string, bool> OnLoginConfirmed; // playerId, displayName, onlineMode
        public event Action OnContinueGameClicked;
        public event Action OnNewGameClicked;
        public event Action OnEnterWhiteboxTestArenaClicked;
        public event Action OnOpenPvPClicked;
        public event Action OnOpenSettingsClicked;

        public void Initialize(UIThemeAndPanelManager uiManager)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();

            BuildLoginPanel();
            BuildMainMenuPanel();
        }

        private void BuildLoginPanel()
        {
            var container = new VisualElement();
            container.AddToClassList("pd-fullscreen-bg");
            container.style.alignItems = Align.Center;
            container.style.justifyContent = Justify.Center;
            _ui.ApplyArtIfPresent(container, "bg_login_title");

            var card = new VisualElement();
            card.AddToClassList("pd-panel");
            card.style.width = 480;
            _ui.ApplyArtIfPresent(card, "frame_panel_main");

            var header = new VisualElement();
            header.AddToClassList("pd-panel-header");
            header.style.flexDirection = FlexDirection.Column;
            header.style.alignItems = Align.FlexStart;

            var title = new Label("PLANET DISCOVER");
            title.AddToClassList("pd-title");
            var sub = new Label("CRÔNICAS DO ÉTER PARTIDO · ACESSO À CONTA");
            sub.AddToClassList("pd-subtitle");
            header.Add(title);
            header.Add(sub);
            card.Add(header);

            _playerIdField = new TextField("Login / ID do Explorador") { value = "kael_01" };
            _playerIdField.AddToClassList("pd-input");
            card.Add(_playerIdField);

            _passwordField = new TextField("Senha Criptografada (PBKDF2-SHA256)") { value = "AnuSovereign#2026", isPasswordField = true };
            _passwordField.AddToClassList("pd-input");
            card.Add(_passwordField);

            string defaultKey = ActivationKeyAuthority.GenerateOfficialActivationKey("SOVR", 1001);
            _activationKeyField = new TextField("Key de Ativação (AES-256 + HMAC)") { value = defaultKey };
            _activationKeyField.AddToClassList("pd-input");
            card.Add(_activationKeyField);

            _displayNameField = new TextField("Nome no Ranking / PvP") { value = "Kael" };
            _displayNameField.AddToClassList("pd-input");
            card.Add(_displayNameField);

            // Pré-registra a conta padrão criptografada na autoridade local/online
            AuthAuthority.RegisterAndActivateAccount("kael_01", "AnuSovereign#2026", defaultKey, out _, out _);

            _statusLabel = new Label("Escudo Anti-Cheat Ativo • Save Exclusivo em Discos de Checkpoint");
            _statusLabel.AddToClassList("pd-status-pill");
            _statusLabel.style.marginBottom = 14;
            card.Add(_statusLabel);

            var btnOnline = new Button(() =>
            {
                if (!TryValidateAndAuthenticate(out string msg))
                {
                    _statusLabel.text = msg;
                    return;
                }
                _statusLabel.text = msg;
                OnLoginConfirmed?.Invoke(CurrentPlayerId, CurrentDisplayName, true);
                _ui.OpenExclusive(ExclusivePanelId.MainMenu);
            }) { text = "AUTENTICAR KEY & ENTRAR ONLINE (VPS)" };
            btnOnline.AddToClassList("pd-btn-primary");
            _ui.ApplyArtIfPresent(btnOnline, "btn_primary_9slice");
            card.Add(btnOnline);

            var btnOffline = new Button(() =>
            {
                if (!TryValidateAndAuthenticate(out string msg))
                {
                    _statusLabel.text = msg;
                    return;
                }
                _statusLabel.text = msg;
                OnLoginConfirmed?.Invoke(CurrentPlayerId, CurrentDisplayName, false);
                _ui.OpenExclusive(ExclusivePanelId.MainMenu);
            }) { text = "VALIDAR KEY & JOGAR MODO LOCAL" };
            btnOffline.AddToClassList("pd-btn-secondary");
            card.Add(btnOffline);

            var btnWhitebox = new Button(() =>
            {
                _ui.CloseAll();
                OnEnterWhiteboxTestArenaClicked?.Invoke();
            }) { text = "🧪 ARENA DE TESTES (CENÁRIO BRANCO · 3 MONSTROS · PARTY 5)" };
            btnWhitebox.AddToClassList("pd-btn-gold");
            btnWhitebox.style.marginTop = 10;
            card.Add(btnWhitebox);

            container.Add(card);
            _ui.RegisterPanel(ExclusivePanelId.Login, container);
        }

        public bool TryValidateAndAuthenticate(out string statusMessage)
        {
            string user = _playerIdField != null ? _playerIdField.value : "kael_01";
            string pass = _passwordField != null ? _passwordField.value : "AnuSovereign#2026";
            string key = _activationKeyField != null ? _activationKeyField.value : string.Empty;

            if (!ActivationKeyAuthority.VerifyActivationKeyCryptographicSignature(key))
            {
                statusMessage = "ACESSO NEGADO: Key de Ativação inválida ou assinatura criptográfica falsificada!";
                return false;
            }

            if (AuthAuthority.AuthenticateLogin(user, pass, key, out string token, out statusMessage))
            {
                ActiveSessionToken = token;
                return true;
            }

            // Se é um novo usuário com uma Key válida ainda não usada, registra e autentica
            if (AuthAuthority.RegisterAndActivateAccount(user, pass, key, out _, out statusMessage))
            {
                if (AuthAuthority.AuthenticateLogin(user, pass, key, out token, out statusMessage))
                {
                    ActiveSessionToken = token;
                    return true;
                }
            }
            return false;
        }

        private void BuildMainMenuPanel()
        {
            var container = new VisualElement();
            container.AddToClassList("pd-fullscreen-bg");
            container.style.alignItems = Align.FlexStart;
            container.style.justifyContent = Justify.Center;
            container.style.paddingLeft = 80;
            _ui.ApplyArtIfPresent(container, "bg_login_title");

            var card = new VisualElement();
            card.AddToClassList("pd-panel");
            card.style.width = 420;
            _ui.ApplyArtIfPresent(card, "frame_panel_main");

            var title = new Label("PLANET DISCOVER");
            title.AddToClassList("pd-title");
            var sub = new Label("MENU PRINCIPAL");
            sub.AddToClassList("pd-subtitle");
            sub.style.marginBottom = 18;
            card.Add(title);
            card.Add(sub);

            AddMenuButton(card, "CONTINUAR JORNADA", "pd-btn-gold", () => { _ui.CloseAll(); OnContinueGameClicked?.Invoke(); });
            AddMenuButton(card, "🧪 ARENA DE TESTES (CENÁRIO BRANCO)", "pd-btn-gold", () => { _ui.CloseAll(); OnEnterWhiteboxTestArenaClicked?.Invoke(); });
            AddMenuButton(card, "NOVO JOGO (HISTÓRIA)", "pd-btn-primary", () => { _ui.CloseAll(); OnNewGameClicked?.Invoke(); });
            AddMenuButton(card, "ARENA PVP ONLINE", "pd-btn-primary", () => OnOpenPvPClicked?.Invoke());
            AddMenuButton(card, "CONFIGURAÇÕES", "pd-btn-secondary", () => OnOpenSettingsClicked?.Invoke());
            AddMenuButton(card, "TROCAR CONTA", "pd-btn-secondary", () => _ui.OpenExclusive(ExclusivePanelId.Login));

            container.Add(card);
            _ui.RegisterPanel(ExclusivePanelId.MainMenu, container);
        }

        private void AddMenuButton(VisualElement parent, string label, string cssClass, Action onClick)
        {
            var btn = new Button(onClick) { text = label };
            btn.AddToClassList(cssClass);
            if (cssClass == "pd-btn-primary")
                _ui.ApplyArtIfPresent(btn, "btn_primary_9slice");
            parent.Add(btn);
        }
    }
}
