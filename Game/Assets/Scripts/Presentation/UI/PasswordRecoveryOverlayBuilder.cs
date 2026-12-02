using System;
using PlanetDiscover.Backend;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal overlay reutilizável AAA de Recuperação de Senha via Resend (Passo 1: Enviar Código 6 dígitos →
    /// Passo 2: Código + Nova Senha + Confirmar). Usado tanto na aba Conta &amp; Sistema de SettingsModalPanel
    /// quanto na Tela de Login de LoginAndMainMenuPanel.
    /// </summary>
    public sealed class PasswordRecoveryOverlayController
    {
        private readonly VisualElement _host;
        private readonly LocalAccountDatabaseService _localDb;
        private readonly Action<string> _onPasswordResetSuccess;

        private VisualElement _overlay;
        private TextField _identifierField;
        private VisualElement _step2Container;
        private TextField _codeField;
        private TextField _newPassField;
        private TextField _confirmPassField;
        private Label _statusLabel;
        private Button _sendCodeBtn;
        private Button _confirmResetBtn;
        private bool _inFlight;

        public bool IsVisible => _overlay != null && _overlay.style.display != DisplayStyle.None;

        public PasswordRecoveryOverlayController(
            VisualElement host,
            LocalAccountDatabaseService localDb = null,
            Action<string> onPasswordResetSuccess = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _localDb = localDb;
            _onPasswordResetSuccess = onPasswordResetSuccess;
            BuildOverlay();
        }

        public void Open(string prefillEmailOrLogin = null)
        {
            if (_overlay == null) BuildOverlay();
            if (_overlay.parent != _host) _host.Add(_overlay);

            _inFlight = false;
            if (_identifierField != null)
                _identifierField.value = prefillEmailOrLogin ?? string.Empty;
            if (_codeField != null) _codeField.value = string.Empty;
            if (_newPassField != null) _newPassField.value = string.Empty;
            if (_confirmPassField != null) _confirmPassField.value = string.Empty;
            if (_step2Container != null) _step2Container.style.display = DisplayStyle.None;
            if (_sendCodeBtn != null)
            {
                _sendCodeBtn.SetEnabled(true);
                _sendCodeBtn.text = "✉  ENVIAR CÓDIGO POR E-MAIL";
            }
            if (_confirmResetBtn != null) _confirmResetBtn.SetEnabled(true);

            SetStatus("Informe o e-mail (ou usuário) da sua conta para receber o código de 6 dígitos via Resend.", isError: false, isSuccess: false);
            _overlay.style.display = DisplayStyle.Flex;
            _overlay.BringToFront();
        }

        public void Close()
        {
            if (_overlay != null)
                _overlay.style.display = DisplayStyle.None;
        }

        private void BuildOverlay()
        {
            _overlay = new VisualElement { name = "password_recovery_overlay", pickingMode = PickingMode.Position };
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.right = 0;
            _overlay.style.top = 0;
            _overlay.style.bottom = 0;
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;
            _overlay.style.backgroundColor = new Color(0.012f, 0.020f, 0.048f, 0.80f);
            _overlay.style.display = DisplayStyle.None;

            _overlay.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _overlay && !_inFlight) Close();
            });

            var card = new VisualElement { name = "password_recovery_card" };
            card.style.width = Length.Percent(92);
            card.style.maxWidth = 490;
            card.style.backgroundColor = new Color(0.040f, 0.068f, 0.145f, 0.98f);
            card.style.paddingLeft = 28;
            card.style.paddingRight = 28;
            card.style.paddingTop = 24;
            card.style.paddingBottom = 22;
            card.style.flexDirection = FlexDirection.Column;
            PDDesignSystem.SetUniformBorder(card, 1.5f, new Color(0.86f, 0.70f, 0.31f, 0.65f));
            card.style.borderTopWidth = 2.5f;
            card.style.borderTopColor = PDDesignSystem.CyanAccent;
            PDDesignSystem.SetUniformRadius(card, 12);

            var headerRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            var kicker = new Label("✦ SEGURANÇA DA CONTA ✦");
            kicker.style.color = PDDesignSystem.CyanAccent;
            kicker.style.fontSize = 10.5f;
            kicker.style.letterSpacing = 1.8f;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            headerRow.Add(kicker);

            var xBtn = PDDesignSystem.CreateButton("✕", PDButtonStyle.Neutral, Close, height: 28f);
            xBtn.style.width = 32;
            xBtn.style.paddingLeft = 0;
            xBtn.style.paddingRight = 0;
            xBtn.style.marginBottom = 0;
            headerRow.Add(xBtn);
            card.Add(headerRow);

            var title = new Label("RECUPERAR SENHA");
            title.style.color = PDDesignSystem.GoldTitle;
            title.style.fontSize = 21;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 6;
            card.Add(title);

            var divider = new VisualElement();
            divider.style.height = 1;
            divider.style.backgroundColor = new Color(0.86f, 0.70f, 0.31f, 0.32f);
            divider.style.marginBottom = 14;
            card.Add(divider);

            card.Add(BuildFieldBlock("E-MAIL OU USUÁRIO CADASTRADO", false, 254, out _identifierField));

            _sendCodeBtn = PDDesignSystem.CreateButton("✉  ENVIAR CÓDIGO POR E-MAIL", PDButtonStyle.Gold, OnSendCodeClicked, height: 42f);
            _sendCodeBtn.name = "pw_recovery_send_code_btn";
            _sendCodeBtn.style.marginTop = 4;
            _sendCodeBtn.style.marginBottom = 10;
            card.Add(_sendCodeBtn);

            // Passo 2: Código de 6 dígitos + Nova Senha
            _step2Container = new VisualElement { name = "pw_recovery_step2" };
            _step2Container.style.display = DisplayStyle.None;
            _step2Container.style.flexDirection = FlexDirection.Column;
            _step2Container.style.marginTop = 4;
            _step2Container.style.paddingTop = 10;
            _step2Container.style.borderTopWidth = 1;
            _step2Container.style.borderTopColor = new Color(0.32f, 0.62f, 0.86f, 0.28f);

            _step2Container.Add(BuildFieldBlock("CÓDIGO DE 6 DÍGITOS (ENVIADO NO E-MAIL)", false, 8, out _codeField));
            _step2Container.Add(BuildFieldBlock("NOVA SENHA (MÍN. 4 CARACTERES)", true, 32, out _newPassField));
            _step2Container.Add(BuildFieldBlock("CONFIRMAR NOVA SENHA", true, 32, out _confirmPassField));

            _confirmResetBtn = PDDesignSystem.CreateButton("✓  CONFIRMAR NOVA SENHA", PDButtonStyle.Sapphire, OnConfirmResetClicked, height: 42f);
            _confirmResetBtn.name = "pw_recovery_confirm_btn";
            _confirmResetBtn.style.marginTop = 4;
            _confirmResetBtn.style.marginBottom = 8;
            _step2Container.Add(_confirmResetBtn);
            card.Add(_step2Container);

            _statusLabel = new Label();
            _statusLabel.name = "pw_recovery_status_label";
            _statusLabel.style.fontSize = 11.5f;
            _statusLabel.style.whiteSpace = WhiteSpace.Normal;
            _statusLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _statusLabel.style.backgroundColor = new Color(0.025f, 0.045f, 0.10f, 0.92f);
            _statusLabel.style.paddingLeft = 12;
            _statusLabel.style.paddingRight = 12;
            _statusLabel.style.paddingTop = 8;
            _statusLabel.style.paddingBottom = 8;
            _statusLabel.style.marginTop = 4;
            _statusLabel.style.marginBottom = 10;
            PDDesignSystem.SetUniformBorder(_statusLabel, 1f, new Color(0.36f, 0.54f, 0.78f, 0.35f));
            PDDesignSystem.SetUniformRadius(_statusLabel, 6);
            card.Add(_statusLabel);

            var cancelBtn = PDDesignSystem.CreateButton("CANCELAR", PDButtonStyle.Neutral, Close, height: 36f);
            cancelBtn.style.marginBottom = 0;
            card.Add(cancelBtn);

            _overlay.Add(card);
            _host.Add(_overlay);
        }

        private static VisualElement BuildFieldBlock(string labelText, bool isPassword, int maxLength, out TextField field)
        {
            var wrap = new VisualElement();
            wrap.style.flexDirection = FlexDirection.Column;
            wrap.style.marginBottom = 8;

            var lbl = new Label(labelText);
            lbl.style.fontSize = 10.5f;
            lbl.style.letterSpacing = 1f;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = PDDesignSystem.TextMuted;
            lbl.style.marginBottom = 4;
            wrap.Add(lbl);

            field = new TextField { value = string.Empty, isPasswordField = isPassword, maxLength = maxLength };
            field.style.height = 38;
            field.style.marginLeft = 0;
            field.style.marginRight = 0;
            if (field.labelElement != null)
                field.labelElement.style.display = DisplayStyle.None;

            var inputBox = field.Q(className: "unity-base-text-field__input") ?? field.Q("unity-text-input");
            if (inputBox != null)
            {
                inputBox.style.backgroundColor = new Color(0.028f, 0.048f, 0.105f, 0.96f);
                inputBox.style.color = Color.white;
                inputBox.style.fontSize = 14;
                inputBox.style.paddingLeft = 10;
                inputBox.style.paddingRight = 10;
                PDDesignSystem.SetUniformBorder(inputBox, 1f, new Color(0.42f, 0.62f, 0.86f, 0.45f));
                PDDesignSystem.SetUniformRadius(inputBox, 6);
                foreach (var te in inputBox.Query<TextElement>().ToList())
                    te.style.color = Color.white;
            }
            wrap.Add(field);
            return wrap;
        }

        private void OnSendCodeClicked()
        {
            if (_inFlight) return;
            string id = _identifierField != null ? _identifierField.value : string.Empty;
            _inFlight = true;
            if (_sendCodeBtn != null) _sendCodeBtn.SetEnabled(false);
            SetStatus("Enviando e-mail de recuperação via Resend…", isError: false, isSuccess: false);

            PasswordRecoveryService.RequestRecoveryCodeAsync(id, res =>
            {
                _inFlight = false;
                if (_sendCodeBtn != null)
                {
                    _sendCodeBtn.SetEnabled(true);
                    _sendCodeBtn.text = "↻  REENVIAR CÓDIGO";
                }
                if (res != null && res.Ok)
                {
                    if (_step2Container != null) _step2Container.style.display = DisplayStyle.Flex;
                    SetStatus(res.Message, isError: false, isSuccess: true);
                }
                else
                {
                    SetStatus(res?.Message ?? "Não foi possível enviar o código.", isError: true, isSuccess: false);
                }
            }, _localDb);
        }

        private void OnConfirmResetClicked()
        {
            if (_inFlight) return;
            string id = _identifierField != null ? _identifierField.value : string.Empty;
            string code = _codeField != null ? _codeField.value : string.Empty;
            string newPw = _newPassField != null ? _newPassField.value : string.Empty;
            string confirmPw = _confirmPassField != null ? _confirmPassField.value : string.Empty;

            _inFlight = true;
            if (_confirmResetBtn != null) _confirmResetBtn.SetEnabled(false);
            SetStatus("Validando código e atualizando senha…", isError: false, isSuccess: false);

            PasswordRecoveryService.ConfirmPasswordResetAsync(id, code, newPw, confirmPw, res =>
            {
                _inFlight = false;
                if (_confirmResetBtn != null) _confirmResetBtn.SetEnabled(true);
                if (res != null && res.Ok)
                {
                    SetStatus(res.Message, isError: false, isSuccess: true);
                    _onPasswordResetSuccess?.Invoke(res.Message);
                }
                else
                {
                    SetStatus(res?.Message ?? "Não foi possível redefinir a senha.", isError: true, isSuccess: false);
                }
            }, _localDb);
        }

        private void SetStatus(string message, bool isError, bool isSuccess)
        {
            if (_statusLabel == null) return;
            _statusLabel.text = message ?? string.Empty;
            _statusLabel.style.color = isError
                ? new Color(1.0f, 0.56f, 0.48f, 1f)
                : (isSuccess ? PDDesignSystem.Emerald : PDDesignSystem.TextMuted);
        }
    }
}
