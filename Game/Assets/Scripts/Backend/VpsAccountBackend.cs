using System;
using System.Globalization;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Ciclo de vida opcional de um backend de contas: encerrar a sessão de jogo
    /// no logout (além de esquecer a sessão de 30 dias).
    /// </summary>
    public interface IAccountSessionLifecycle
    {
        void SignOut();
    }

    /// <summary>
    /// <see cref="IAccountBackend"/> do banco da VPS (rotas /api/account/*, SQLite + argon2id).
    /// A conta vive na VPS; no PC fica só um espelho local (mesma pasta de saves e hash PBKDF2)
    /// usado como cache e como fallback quando o servidor está inalcançável (modo offline).
    /// O token da VPS vai para o <see cref="ISessionStore"/> (CryptoVault) com prefixo "vps1:"; nunca a senha.
    /// Toda a lógica é escrita uma vez em estilo callback: o jogo usa a versão assíncrona
    /// (<see cref="IAsyncAccountBackend"/>, sem congelar a tela); a API síncrona de
    /// <see cref="IAccountBackend"/> roda a mesma lógica com transporte bloqueante (testes).
    /// </summary>
    public sealed class VpsAccountBackend : IAccountBackend, IAsyncAccountBackend, IEmailAccountBackend, IAccountEmailLinking, IAccountSessionLifecycle
    {
        public const string TokenPrefix = "vps1:";
        public const int MinPasswordLength = 6;

        private readonly LocalAccountAuthProvider _local;
        private readonly ISessionStore _store;
        private readonly VpsAccountApiClient _api;
        private readonly Func<DateTime> _utcNow;
        private readonly VpsSaveSync _sync;

        public static VpsAccountBackend ActiveBackend { get; private set; }

        private string _playToken;
        private string _remoteEmail;
        private string _activeLocalAccountId;
        private string _activeRemoteAccountId;
        private bool _quitHooked;

        public VpsAccountBackend(LocalAccountAuthProvider local, ISessionStore store, VpsAccountApiClient api, Func<DateTime> utcNow = null)
        {
            _local = local ?? throw new ArgumentNullException(nameof(local));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _sync = new VpsSaveSync(_api, () => _playToken, HandleUnauthorized);
            ActiveBackend = this;
        }

        public LocalAccountAuthProvider Local => _local;
        public VpsSaveSync SaveSync => _sync;
        /// <summary>True quando a sessão atual está validada pela VPS (saves sincronizam).</summary>
        public bool IsOnline => !string.IsNullOrEmpty(_playToken);
        public string ActivePlayToken => _playToken;
        public string ActiveRemoteAccountId => _activeRemoteAccountId;
        public string ActiveRemoteEmail => _remoteEmail;
        public string ActiveApiBaseUrl => _api != null ? _api.BaseUrl : BackendEndpointConfig.DefaultProductionApiUrl;
        public string LastModeMessage { get; private set; } = "";

        /// <summary>Sessão validada pela VPS numa conta ainda sem e-mail.</summary>
        public bool NeedsEmail => IsOnline && LastModeMessage == "online" && string.IsNullOrEmpty(_remoteEmail);

        public const string SetEmailOfflineMessage = "Sem conexão com o servidor. Tente salvar o e-mail de novo em instantes.";
        public const string EmailSavedMessage = "E-mail salvo! Sua conta está protegida.";

        public bool SetEmail(string email, out string message)
        {
            AuthResult result = null;
            SetEmailCore(email, true, r => result = r);
            message = result?.Message ?? "Sem resposta do servidor.";
            return result != null && result.Ok;
        }

        public void SetEmailAsync(string email, Action<AuthResult> done) => SetEmailCore(email, false, done);

        private void SetEmailCore(string email, bool blocking, Action<AuthResult> done)
        {
            string clean = AccountInputRules.NormalizeEmail(email);
            string invalid = AccountInputRules.ValidateEmail(clean);
            if (invalid != null) { done(AuthResult.Fail(invalid)); return; }
            if (!IsOnline || LastModeMessage != "online") { done(AuthResult.Fail(SetEmailOfflineMessage)); return; }
            string accountId = _activeLocalAccountId;
            _api.SetEmail(_playToken, clean, blocking, r =>
            {
                if (r.Ok && r.Body.ok)
                {
                    _remoteEmail = r.Body.account != null && !string.IsNullOrEmpty(r.Body.account.email) ? r.Body.account.email : clean;
                    var local = Db.FindAccountById(accountId);
                    if (local != null) Db.UpsertRemoteMirrorAccount(local.Username, null, null, null, _remoteEmail);
                    done(AuthResult.Success(local, EmailSavedMessage));
                    return;
                }
                if (r.ShouldFallbackOffline) { done(AuthResult.Fail(SetEmailOfflineMessage)); return; }
                if (r.Status == 401) { HandleUnauthorized(); done(AuthResult.Fail("Sessão expirada. Entre de novo para salvar o e-mail.")); return; }
                // Outra sessão já salvou um e-mail: não pede mais nesta sessão.
                if (r.Body?.code == "email_already_set") _remoteEmail = "(já definido)";
                done(AuthResult.Fail(!string.IsNullOrEmpty(r.Body?.error) ? r.Body.error : $"Não foi possível salvar o e-mail (erro {r.Status})."));
            });
        }

        private LocalAccountDatabaseService Db => _local.Database;

        // ==================================================================
        // API síncrona (IAccountBackend) — mesma lógica, transporte bloqueante
        // ==================================================================
        private static bool RunSync(Action<Action<AuthResult>> core, out LocalAccountRecord account, out string message)
        {
            AuthResult result = null;
            core(r => result = r);
            if (result == null) result = AuthResult.Fail("Sem resposta do servidor.");
            account = result.Ok ? result.Account : null;
            message = result.Message;
            return result.Ok;
        }

        public bool Login(string username, string password, out LocalAccountRecord account, out string message) =>
            RunSync(done => LoginCore(username, password, true, done), out account, out message);

        /// <summary>Sem e-mail a VPS recusa o cadastro: use a sobrecarga com e-mail.</summary>
        public bool Register(string username, string password, string confirmPassword, out LocalAccountRecord account, out string message) =>
            RunSync(done => RegisterCore(null, username, password, confirmPassword, true, done), out account, out message);

        public bool Register(string email, string username, string password, string confirmPassword, out LocalAccountRecord account, out string message) =>
            RunSync(done => RegisterCore(email, username, password, confirmPassword, true, done), out account, out message);

        public bool TryAuthenticateWithSession(AuthSessionCredential credential, out LocalAccountRecord account, out string message) =>
            RunSync(done => ResumeCore(credential, true, done), out account, out message);

        public AuthSessionCredential IssuePersistentSession(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc)
        {
            AuthSessionCredential cred = null;
            IssueCore(account, lifetime, nowUtc, true, c => cred = c);
            return cred;
        }

        // ==================================================================
        // API assíncrona (IAsyncAccountBackend) — usada pelo jogo
        // ==================================================================
        public void LoginAsync(string username, string password, Action<AuthResult> done) =>
            LoginCore(username, password, false, done);

        public void RegisterAsync(string username, string password, string confirmPassword, Action<AuthResult> done) =>
            RegisterCore(null, username, password, confirmPassword, false, done);

        public void RegisterAsync(string email, string username, string password, string confirmPassword, Action<AuthResult> done) =>
            RegisterCore(email, username, password, confirmPassword, false, done);

        public void TryAuthenticateWithSessionAsync(AuthSessionCredential credential, Action<AuthResult> done) =>
            ResumeCore(credential, false, done);

        public void IssuePersistentSessionAsync(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc, Action<AuthSessionCredential> done) =>
            IssueCore(account, lifetime, nowUtc, false, done);

        // ==================================================================
        // Lógica (estilo callback)
        // ==================================================================
        private void LoginCore(string username, string password, bool blocking, Action<AuthResult> done, bool allowNetworkRetry = true)
        {
            string identifier = (username ?? string.Empty).Trim();
            string missing = AccountInputRules.ValidateLogin(identifier, password);
            if (missing != null) { done(AuthResult.Fail(missing)); return; }

            _api.Login(identifier, password, false, blocking, r =>
            {
                if (r.IsNetworkFailure && allowNetworkRetry)
                {
                    LoginCore(identifier, password, blocking, done, allowNetworkRetry: false);
                    return;
                }
                if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
                {
                    var account = AcceptRemote(identifier, password, r.Body);
                    done(AuthResult.Success(account, $"Bem-vindo de volta, {account.Username}! Conta e saves carregados da VPS."));
                    return;
                }
                if (r.ShouldFallbackOffline) { done(LoginOffline(identifier, password)); return; }
                if (r.Status == 429)
                {
                    done(AuthResult.Fail($"Muitas tentativas. Aguarde {Math.Max(1, r.Body?.retryAfterSec ?? 60)}s e tente de novo."));
                    return;
                }

                // 401 com conta criada só neste PC (antes da VPS): entra nela localmente.
                // Criar a conta online exige e-mail, então não sobe sozinha para a VPS.
                var local = r.Status == 401 && !AccountInputRules.LooksLikeEmail(identifier) && Db.VerifyLocalPassword(identifier, password)
                    ? Db.FindAccountByUsername(identifier) : null;
                if (local != null && string.IsNullOrEmpty(local.RemoteAccountId))
                {
                    if (!_local.Login(identifier, password, out var acc, out string msg)) { done(AuthResult.Fail(msg)); return; }
                    ClearPlaySession();
                    LastModeMessage = "local";
                    done(AuthResult.Success(acc, LocalOnlyAccountMessage));
                    return;
                }

                done(AuthResult.Fail(!string.IsNullOrEmpty(r.Body?.error) ? r.Body.error : "E-mail/usuário ou senha incorretos."));
            });
        }

        public const string LocalOnlyAccountMessage =
            "Entrou na conta deste PC. Para salvar na nuvem, crie sua conta online com e-mail na aba CRIAR CONTA.";
        public const string RegisterNeedsInternetMessage =
            "Sem conexão com o servidor. Criar conta precisa de internet: tente de novo em instantes.";

        private AuthResult LoginOffline(string identifier, string password)
        {
            string user = identifier;
            if (AccountInputRules.LooksLikeEmail(identifier))
            {
                var byEmail = Db.FindAccountByEmail(identifier);
                if (byEmail != null) user = byEmail.Username;
            }
            if (!_local.Login(user, password, out var account, out _))
                return AuthResult.Fail("Servidor offline e conta não encontrada neste PC. Tente de novo com internet.");
            ClearPlaySession();
            LastModeMessage = "offline";
            return AuthResult.Success(account, $"Modo offline: entrou como {account.Username}. Os saves sobem para a VPS no próximo login online.");
        }

        private void RegisterCore(string email, string username, string password, string confirmPassword, bool blocking, Action<AuthResult> done)
        {
            string cleanEmail = AccountInputRules.NormalizeEmail(email);
            string cleanUser = (username ?? string.Empty).Trim();
            string invalid = AccountInputRules.ValidateRegistration(cleanEmail, cleanUser, password, confirmPassword);
            if (invalid != null) { done(AuthResult.Fail(invalid)); return; }

            var existingLocal = Db.FindAccountByUsername(cleanUser);
            if (existingLocal != null && !Db.VerifyLocalPassword(cleanUser, password))
            {
                done(AuthResult.Fail($"O usuário '{cleanUser}' já existe neste PC! Use a aba ENTRAR."));
                return;
            }

            _api.Register(cleanEmail, cleanUser, password, false, blocking, r =>
            {
                if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
                {
                    var account = AcceptRemote(cleanUser, password, r.Body);
                    done(AuthResult.Success(account, $"Conta '{account.Username}' criada no banco da VPS! Saves sincronizados na nuvem."));
                    return;
                }
                if (r.IsNetworkFailure)
                {
                    // Se o timeout/queda ocorreu logo após o servidor gravar a conta (HTTP 499 no nginx),
                    // um login imediato com as mesmas credenciais recupera a conta recém-criada sem erro falso.
                    _api.Login(cleanEmail, password, false, blocking, loginRecovery =>
                    {
                        if (loginRecovery.Ok && loginRecovery.Body.ok && !string.IsNullOrEmpty(loginRecovery.Body.token))
                        {
                            var account = AcceptRemote(cleanUser, password, loginRecovery.Body);
                            done(AuthResult.Success(account, $"Conta '{account.Username}' criada no banco da VPS! Saves sincronizados na nuvem."));
                            return;
                        }
                        done(AuthResult.Fail(RegisterNeedsInternetMessage));
                    });
                    return;
                }
                if (r.ShouldFallbackOffline) { done(AuthResult.Fail(RegisterNeedsInternetMessage)); return; }
                if (r.Status == 429)
                {
                    done(AuthResult.Fail($"Muitos cadastros seguidos. Aguarde {Math.Max(1, r.Body?.retryAfterSec ?? 60)}s e tente de novo."));
                    return;
                }
                // Mensagem real do servidor (e-mail em uso, usuário em uso, e-mail inválido…).
                done(AuthResult.Fail(!string.IsNullOrEmpty(r.Body?.error) ? r.Body.error : $"Não foi possível criar a conta (erro {r.Status})."));
            });
        }

        private LocalAccountRecord AcceptRemote(string typedIdentifier, string password, VpsAuthResponseDto body)
        {
            string display = body.account != null ? body.account.displayName : null;
            string remoteId = body.account != null ? body.account.accountId : null;
            string email = body.account != null ? body.account.email : null;
            // O espelho local usa sempre o usuário da VPS (o jogador pode ter digitado o e-mail).
            string username = body.account != null && !string.IsNullOrWhiteSpace(body.account.username)
                ? body.account.username
                : typedIdentifier;
            var account = Db.UpsertRemoteMirrorAccount(username, password, remoteId, display, email);
            PlanetDiscover.Core.Items.PlayerEntitlements.Apply(body.account != null && body.account.isPremium, body.account?.premiumUntil, "vps_login");
            _playToken = body.token;
            _remoteEmail = email;
            _activeLocalAccountId = account.AccountId;
            _activeRemoteAccountId = !string.IsNullOrEmpty(remoteId) ? remoteId : account.AccountId;
            LastModeMessage = "online";
            ActiveBackend = this;
            HookQuit();
            return account;
        }

        private void IssueCore(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc, bool blocking, Action<AuthSessionCredential> done)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            bool isActiveOnline = IsOnline && string.Equals(_activeLocalAccountId, account.AccountId, StringComparison.Ordinal);
            if (!isActiveOnline)
            {
                // Offline ou conta só local: token local (validado pelo banco do PC).
                done(_local.IssuePersistentSession(account, lifetime, nowUtc));
                return;
            }
            _api.RefreshSession(_playToken, true, blocking, r =>
            {
                if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
                {
                    _playToken = r.Body.token;
                    done(new AuthSessionCredential
                    {
                        AccountId = account.AccountId,
                        DisplayName = string.IsNullOrEmpty(account.DisplayName) ? account.Username : account.DisplayName,
                        Token = TokenPrefix + r.Body.token,
                        ExpiresAtIso = NormalizeIso(r.Body.expiresAt, nowUtc, lifetime)
                    });
                    return;
                }
                if (r.Status == 401) HandleUnauthorized();
                done(_local.IssuePersistentSession(account, lifetime, nowUtc));
            });
        }

        private static string NormalizeIso(string serverIso, DateTime nowUtc, TimeSpan lifetime)
        {
            if (TryParseUtc(serverIso, out DateTime parsed))
                return parsed.ToString("yyyy-MM-ddTHH:mm:ssZ");
            DateTime baseUtc = nowUtc.Kind == DateTimeKind.Utc ? nowUtc : nowUtc.ToUniversalTime();
            return baseUtc.Add(lifetime).ToString("yyyy-MM-ddTHH:mm:ssZ");
        }

        private static bool TryParseUtc(string iso, out DateTime utc) =>
            DateTime.TryParse(iso ?? string.Empty, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc);

        private void ResumeCore(AuthSessionCredential credential, bool blocking, Action<AuthResult> done, bool allowNetworkRetry = true)
        {
            if (credential == null || string.IsNullOrEmpty(credential.Token) || string.IsNullOrEmpty(credential.AccountId))
            {
                done(AuthResult.Fail("Sessão inválida."));
                return;
            }
            if (!credential.Token.StartsWith(TokenPrefix, StringComparison.Ordinal))
            {
                bool ok = _local.TryAuthenticateWithSession(credential, out var acc, out string msg);
                done(ok ? AuthResult.Success(acc, msg) : AuthResult.Fail(msg));
                return;
            }

            string token = credential.Token.Substring(TokenPrefix.Length);
            var local = Db.FindAccountById(credential.AccountId);
            if (local == null) { done(AuthResult.Fail("Conta da sessão não encontrada neste PC.")); return; }

            _api.ValidateSession(token, blocking, r =>
            {
                if (r.IsNetworkFailure && allowNetworkRetry)
                {
                    ResumeCore(credential, blocking, done, allowNetworkRetry: false);
                    return;
                }
                if (r.Ok && r.Body.ok)
                {
                    var account = ActivateResumed(local, credential.AccountId, token, "online");
                    _remoteEmail = r.Body.account != null ? r.Body.account.email : null;
                    PlanetDiscover.Core.Items.PlayerEntitlements.Apply(r.Body.account != null && r.Body.account.isPremium, r.Body.account?.premiumUntil, "vps_resume");
                    if (!string.IsNullOrEmpty(_remoteEmail) && string.IsNullOrEmpty(account.Email))
                        account = Db.UpsertRemoteMirrorAccount(account.Username, null, null, null, _remoteEmail);
                    MaybeSlideSession(account, credential, r.Body.expiresAt, blocking, () =>
                        done(AuthResult.Success(account, $"Bem-vindo de volta, {account.Username}! Conta e saves carregados da VPS.")));
                    return;
                }
                if (r.ShouldFallbackOffline)
                {
                    // Sem servidor: a validade local (expiresAt) já foi checada pela fachada.
                    var account = ActivateResumed(local, credential.AccountId, token, "offline");
                    done(AuthResult.Success(account, $"Modo offline: entrou como {account.Username}."));
                    return;
                }
                done(AuthResult.Fail(r.Status == 401 ? "Sessão expirada ou revogada. Entre de novo." : "Sessão inválida."));
            });
        }

        private LocalAccountRecord ActivateResumed(LocalAccountRecord local, string accountId, string token, string mode)
        {
            Db.ActivateAccount(local);
            var account = Db.FindAccountById(accountId) ?? local;
            _playToken = token; // offline: tenta sincronizar quando a rede voltar
            _activeLocalAccountId = account.AccountId;
            LastModeMessage = mode;
            HookQuit();
            return account;
        }

        /// <summary>Renova a sessão de 30 dias quando faltam menos de 15 dias (token rotacionado e salvo no cofre).</summary>
        private void MaybeSlideSession(LocalAccountRecord account, AuthSessionCredential old, string serverExpiresAt, bool blocking, Action then)
        {
            if (!TryParseUtc(serverExpiresAt, out DateTime exp) || exp - _utcNow() > TimeSpan.FromDays(15)) { then(); return; }
            _api.RefreshSession(_playToken, true, blocking, r =>
            {
                if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
                {
                    _playToken = r.Body.token;
                    _store.Save(new AuthSessionCredential
                    {
                        AccountId = account.AccountId,
                        DisplayName = old.DisplayName,
                        Token = TokenPrefix + r.Body.token,
                        ExpiresAtIso = NormalizeIso(r.Body.expiresAt, _utcNow(), TimeSpan.FromDays(PersistentAuthSession.DurationDays))
                    });
                }
                then();
            });
        }

        public void InvalidatePersistentSession(string accountId)
        {
            // Revoga no servidor (sem bloquear) o token de 30 dias guardado no cofre, se for da VPS.
            if (_store.TryLoad(out var cred) && cred != null &&
                (string.IsNullOrEmpty(accountId) || string.Equals(cred.AccountId, accountId, StringComparison.Ordinal)) &&
                !string.IsNullOrEmpty(cred.Token) && cred.Token.StartsWith(TokenPrefix, StringComparison.Ordinal))
            {
                string token = cred.Token.Substring(TokenPrefix.Length);
                // Se o token salvo é a sessão de jogo atual, ela segue até o logout (SignOut);
                // só deixa de ser retomada no próximo boot (o cofre é apagado pela fachada).
                if (!string.Equals(token, _playToken, StringComparison.Ordinal))
                    _api.LogoutAsync(token);
            }
            if (!string.IsNullOrEmpty(accountId))
                _local.InvalidatePersistentSession(accountId);
        }

        /// <summary>Logout sem congelar: envia pendências e encerra a sessão no servidor em segundo plano.</summary>
        public void SignOut()
        {
            PlanetDiscover.Core.Items.PlayerEntitlements.Clear("signout");
            string token = _playToken;
            _playToken = null;
            _remoteEmail = null;
            _activeLocalAccountId = null;
            if (string.IsNullOrEmpty(token)) { _sync.Detach(); return; }
            _sync.FlushAsync(token, _ => _api.LogoutAsync(token));
        }

        private void ClearPlaySession()
        {
            _sync.Detach();
            _playToken = null;
            _remoteEmail = null;
            _activeLocalAccountId = null;
        }

        private void HandleUnauthorized()
        {
            _playToken = null;
            LastModeMessage = "sessão da VPS expirou — saves só locais até entrar de novo";
        }

        // ------------------------------------------------------------------
        // Troca de senha (não usada pela UI do jogo; síncrona)
        // ------------------------------------------------------------------
        public bool ChangePassword(string username, string currentPassword, string newPassword, string confirmNewPassword,
            out LocalAccountRecord account, out string message)
        {
            account = null;
            var local = Db.FindAccountByUsername(username);
            if (local == null || string.IsNullOrEmpty(local.RemoteAccountId))
                return _local.ChangePassword(username, currentPassword, newPassword, confirmNewPassword, out account, out message);

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < MinPasswordLength)
            {
                message = $"Senha muito curta: digite pelo menos {MinPasswordLength} caracteres.";
                return false;
            }
            if (confirmNewPassword != null && !string.Equals(newPassword, confirmNewPassword, StringComparison.Ordinal))
            {
                message = LocalAccountDatabaseService.PasswordMismatchMessage;
                return false;
            }

            string token = _playToken;
            bool tokenIsForThisAccount = string.Equals(_activeLocalAccountId, local.AccountId, StringComparison.Ordinal);
            if (string.IsNullOrEmpty(token) || !tokenIsForThisAccount)
            {
                VpsResult<VpsAuthResponseDto> login = null;
                _api.Login(local.Username, currentPassword, false, true, r => login = r);
                if (login.ShouldFallbackOffline) { message = "Sem conexão com a VPS. Conecte-se para trocar a senha."; return false; }
                if (!login.Ok || !login.Body.ok) { message = "Senha atual incorreta."; return false; }
                token = login.Body.token;
            }

            VpsResult<VpsAuthResponseDto> res = null;
            _api.ChangePassword(token, currentPassword, newPassword, false, true, r => res = r);
            if (res.ShouldFallbackOffline) { message = "Sem conexão com a VPS. Conecte-se para trocar a senha."; return false; }
            if (!res.Ok || !res.Body.ok)
            {
                message = res.Status == 401 ? "Senha atual incorreta." : (res.Body?.error ?? "Não foi possível trocar a senha.");
                return false;
            }

            // Servidor revogou TODAS as sessões; a nova sessão de jogo segue válida.
            account = Db.UpsertRemoteMirrorAccount(local.Username, newPassword, local.RemoteAccountId, local.DisplayName);
            _local.InvalidatePersistentSession(account.AccountId);
            if (tokenIsForThisAccount && IsOnline) _playToken = res.Body.token;
            else _api.LogoutAsync(res.Body.token);
            message = "Senha alterada na VPS. Todas as sessões automáticas foram encerradas.";
            return true;
        }

        public LocalJsonSaveRepository CreateSaveRepositoryForAccount(LocalAccountRecord account)
        {
            var repo = _local.CreateSaveRepositoryForAccount(account);
            if (account != null && IsOnline && string.Equals(_activeLocalAccountId, account.AccountId, StringComparison.Ordinal))
                _sync.Attach(repo, reconcileNow: true);
            return repo;
        }

        public LocalAccountRecord FindAccountById(string accountId) => _local.FindAccountById(accountId);

        /// <summary>
        /// Envia o estado atual de Soberanos, Cristais, Minerais, Matéria Orgânica, Itens e Naves da GameSession
        /// para o Dashboard do Portal Launcher e resgata automaticamente quaisquer compras pendentes da Loja do Portal.
        /// </summary>
        public void SyncGameProfileAndClaimPortalPurchases(GameSession session, Action<string> onEntitlementsDelivered = null)
        {
            if (session == null || !IsOnline) return;
            string token = _playToken;
            if (string.IsNullOrEmpty(token)) return;

            _api.ClaimPortalEntitlementsAsync(token, claimRes =>
            {
                if (claimRes != null && claimRes.Ok && claimRes.Body != null && claimRes.Body.ok && claimRes.Body.claimedCount > 0)
                {
                    if (PortalEntitlementsApplier.ApplyClaimedGrants(session, claimRes.Body, out string msg))
                        onEntitlementsDelivered?.Invoke(msg);
                }

                var snapshot = GameProfileSummaryBuilder.BuildFromSession(session, session.ActiveSaveSlot > 0 ? $"save_slot_{session.ActiveSaveSlot}" : "live");
                if (snapshot != null)
                    _api.PostGameProfileAsync(token, snapshot);
            });
        }

        private void HookQuit()
        {
            if (_quitHooked || !Application.isPlaying) return;
            _quitHooked = true;
            Application.quitting += () =>
            {
                try { _sync.FlushBlocking(3, totalBudgetSeconds: 5); } catch { /* sair sem travar */ }
            };
        }
    }
}
