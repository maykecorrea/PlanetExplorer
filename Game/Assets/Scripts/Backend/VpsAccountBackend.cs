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
    public sealed class VpsAccountBackend : IAccountBackend, IAsyncAccountBackend, IAccountSessionLifecycle
    {
        public const string TokenPrefix = "vps1:";
        public const int MinPasswordLength = 6;

        private readonly LocalAccountAuthProvider _local;
        private readonly ISessionStore _store;
        private readonly VpsAccountApiClient _api;
        private readonly Func<DateTime> _utcNow;
        private readonly VpsSaveSync _sync;

        private string _playToken;
        private string _activeLocalAccountId;
        private bool _quitHooked;

        public VpsAccountBackend(LocalAccountAuthProvider local, ISessionStore store, VpsAccountApiClient api, Func<DateTime> utcNow = null)
        {
            _local = local ?? throw new ArgumentNullException(nameof(local));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _sync = new VpsSaveSync(_api, () => _playToken, HandleUnauthorized);
        }

        public LocalAccountAuthProvider Local => _local;
        public VpsSaveSync SaveSync => _sync;
        /// <summary>True quando a sessão atual está validada pela VPS (saves sincronizam).</summary>
        public bool IsOnline => !string.IsNullOrEmpty(_playToken);
        public string LastModeMessage { get; private set; } = "";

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

        public bool Register(string username, string password, string confirmPassword, out LocalAccountRecord account, out string message) =>
            RunSync(done => RegisterCore(username, password, confirmPassword, true, done), out account, out message);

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
            RegisterCore(username, password, confirmPassword, false, done);

        public void TryAuthenticateWithSessionAsync(AuthSessionCredential credential, Action<AuthResult> done) =>
            ResumeCore(credential, false, done);

        public void IssuePersistentSessionAsync(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc, Action<AuthSessionCredential> done) =>
            IssueCore(account, lifetime, nowUtc, false, done);

        // ==================================================================
        // Lógica (estilo callback)
        // ==================================================================
        private void LoginCore(string username, string password, bool blocking, Action<AuthResult> done)
        {
            string cleanUser = (username ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanUser) || string.IsNullOrEmpty(password))
            {
                done(AuthResult.Fail("Informe seu Login e Senha para entrar."));
                return;
            }

            _api.Login(cleanUser, password, false, blocking, r =>
            {
                if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
                {
                    var account = AcceptRemote(cleanUser, password, r.Body);
                    done(AuthResult.Success(account, $"Bem-vindo de volta, {account.Username}! Conta e saves carregados da VPS."));
                    return;
                }
                if (r.ShouldFallbackOffline) { done(LoginOffline(cleanUser, password)); return; }
                if (r.Status == 429)
                {
                    done(AuthResult.Fail($"Muitas tentativas. Aguarde {Math.Max(1, r.Body?.retryAfterSec ?? 60)}s e tente de novo."));
                    return;
                }

                // 401: pode ser conta criada só neste PC antes da VPS → migra para o banco da VPS.
                var local = r.Status == 401 && Db.VerifyLocalPassword(cleanUser, password) ? Db.FindAccountByUsername(cleanUser) : null;
                if (local != null && string.IsNullOrEmpty(local.RemoteAccountId))
                {
                    if (password.Length < MinPasswordLength)
                    {
                        if (!_local.Login(cleanUser, password, out var acc, out string msg)) { done(AuthResult.Fail(msg)); return; }
                        ClearPlaySession();
                        LastModeMessage = "local";
                        done(AuthResult.Success(acc, $"Entrou na conta local. Troque a senha (mín. {MinPasswordLength}) para salvar na VPS."));
                        return;
                    }
                    _api.Register(local.Username, password, false, blocking, reg =>
                    {
                        if (reg.Ok && reg.Body.ok && !string.IsNullOrEmpty(reg.Body.token))
                        {
                            var account = AcceptRemote(local.Username, password, reg.Body);
                            done(AuthResult.Success(account, $"Conta '{account.Username}' enviada para a VPS. Seus saves agora ficam na nuvem."));
                        }
                        else if (reg.ShouldFallbackOffline) done(LoginOffline(cleanUser, password));
                        else if (reg.Status == 409) done(AuthResult.Fail($"O login '{local.Username}' já pertence a outra conta na VPS. Crie outro login."));
                        else done(AuthResult.Fail(reg.Body?.error ?? "Login ou senha incorretos."));
                    });
                    return;
                }

                done(AuthResult.Fail(!string.IsNullOrEmpty(r.Body?.error) ? r.Body.error : "Login ou senha incorretos."));
            });
        }

        private AuthResult LoginOffline(string user, string password)
        {
            if (!_local.Login(user, password, out var account, out _))
                return AuthResult.Fail("Servidor offline e conta não encontrada neste PC. Tente de novo com internet.");
            ClearPlaySession();
            LastModeMessage = "offline";
            return AuthResult.Success(account, $"Modo offline: entrou como {account.Username}. Os saves sobem para a VPS no próximo login online.");
        }

        private void RegisterCore(string username, string password, string confirmPassword, bool blocking, Action<AuthResult> done)
        {
            string cleanUser = (username ?? string.Empty).Trim();
            if (cleanUser.Length < 3 || cleanUser.Length > 24) { done(AuthResult.Fail("Login inválido: use entre 3 e 24 caracteres.")); return; }
            if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            {
                done(AuthResult.Fail($"Senha muito curta: digite pelo menos {MinPasswordLength} caracteres."));
                return;
            }
            if (confirmPassword != null && !string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                done(AuthResult.Fail(LocalAccountDatabaseService.PasswordMismatchMessage));
                return;
            }

            var existingLocal = Db.FindAccountByUsername(cleanUser);
            if (existingLocal != null && !Db.VerifyLocalPassword(cleanUser, password))
            {
                done(AuthResult.Fail($"O login '{cleanUser}' já existe neste PC! Use a aba ENTRAR."));
                return;
            }

            _api.Register(cleanUser, password, false, blocking, r =>
            {
                if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
                {
                    var account = AcceptRemote(cleanUser, password, r.Body);
                    done(AuthResult.Success(account, $"Conta '{account.Username}' criada no banco da VPS! Saves sincronizados na nuvem."));
                    return;
                }
                if (r.ShouldFallbackOffline)
                {
                    if (existingLocal != null) { done(AuthResult.Fail($"O login '{cleanUser}' já existe neste PC! Use a aba ENTRAR.")); return; }
                    if (!_local.Register(cleanUser, password, confirmPassword, out var acc, out string msg)) { done(AuthResult.Fail(msg)); return; }
                    ClearPlaySession();
                    LastModeMessage = "offline";
                    done(AuthResult.Success(acc, $"Servidor offline: conta '{cleanUser}' criada neste PC. Ela sobe para a VPS no próximo login online."));
                    return;
                }
                if (r.Status == 429) { done(AuthResult.Fail("Muitos cadastros seguidos. Aguarde e tente de novo.")); return; }
                done(AuthResult.Fail(!string.IsNullOrEmpty(r.Body?.error) ? r.Body.error : "Não foi possível criar a conta."));
            });
        }

        private LocalAccountRecord AcceptRemote(string username, string password, VpsAuthResponseDto body)
        {
            string display = body.account != null ? body.account.displayName : null;
            string remoteId = body.account != null ? body.account.accountId : null;
            var account = Db.UpsertRemoteMirrorAccount(username, password, remoteId, display);
            _playToken = body.token;
            _activeLocalAccountId = account.AccountId;
            LastModeMessage = "online";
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

        private void ResumeCore(AuthSessionCredential credential, bool blocking, Action<AuthResult> done)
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
                if (r.Ok && r.Body.ok)
                {
                    var account = ActivateResumed(local, credential.AccountId, token, "online");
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
            string token = _playToken;
            _playToken = null;
            _activeLocalAccountId = null;
            if (string.IsNullOrEmpty(token)) { _sync.Detach(); return; }
            _sync.FlushAsync(token, _ => _api.LogoutAsync(token));
        }

        private void ClearPlaySession()
        {
            _sync.Detach();
            _playToken = null;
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
