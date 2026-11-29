using System;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Orquestra emissão, validação, expiração e limpeza da sessão de 30 dias.
    /// A UI só fala com esta fachada — <see cref="ISessionStore"/> e
    /// <see cref="IAccountBackend"/> podem ser trocados (ex.: refresh
    /// token da API da VPS) sem alterar o fluxo de login, o checkbox ou o logout.
    /// </summary>
    public sealed class PersistentAuthSession
    {
        public const int DurationDays = 30;

        private readonly ISessionStore _store;
        private readonly IAccountBackend _auth;
        private readonly Func<DateTime> _utcNow;

        public PersistentAuthSession(ISessionStore store, IAccountBackend auth, Func<DateTime> utcNow = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public ISessionStore Store => _store;
        public IAccountBackend Auth => _auth;

        public void Remember(LocalAccountRecord account)
        {
            if (account == null)
                throw new ArgumentNullException(nameof(account));

            var credential = _auth.IssuePersistentSession(account, TimeSpan.FromDays(DurationDays), _utcNow());
            _store.Save(credential);
        }

        public bool TryResume(out LocalAccountRecord account, out string message)
        {
            account = null;
            if (!_store.TryLoad(out var credential))
            {
                message = "Nenhuma sessão persistente.";
                return false;
            }

            if (!credential.TryGetExpiresAtUtc(out DateTime expiresAtUtc) || expiresAtUtc <= _utcNow())
            {
                Forget(credential.AccountId);
                message = "Sessão expirada.";
                return false;
            }

            if (!_auth.TryAuthenticateWithSession(credential, out account, out message))
            {
                Forget(credential.AccountId);
                account = null;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Apaga a credencial no dispositivo e revoga o hash na conta.
        /// Usado em TROCAR CONTA, logout e no cancelamento de "Conectando como…".
        /// </summary>
        public void Forget(string accountId = null)
        {
            if (string.IsNullOrEmpty(accountId) && _store.TryLoad(out var existing))
                accountId = existing.AccountId;

            if (!string.IsNullOrEmpty(accountId))
                _auth.InvalidatePersistentSession(accountId);

            _store.Clear();
        }

        // =====================================================================
        // API ASSÍNCRONA (o jogo usa esta — nunca congela a tela esperando a VPS)
        // Backends sem IAsyncAccountBackend (local) respondem na hora pelo caminho síncrono.
        // =====================================================================

        private IAsyncAccountBackend AsyncAuth => _auth as IAsyncAccountBackend;

        public void LoginAsync(string username, string password, Action<AuthResult> done)
        {
            if (AsyncAuth != null) { AsyncAuth.LoginAsync(username, password, r => done?.Invoke(r)); return; }
            bool ok = _auth.Login(username, password, out var account, out string message);
            done?.Invoke(ok ? AuthResult.Success(account, message) : AuthResult.Fail(message));
        }

        public void RegisterAsync(string username, string password, string confirmPassword, Action<AuthResult> done)
        {
            if (AsyncAuth != null) { AsyncAuth.RegisterAsync(username, password, confirmPassword, r => done?.Invoke(r)); return; }
            bool ok = _auth.Register(username, password, confirmPassword, out var account, out string message);
            done?.Invoke(ok ? AuthResult.Success(account, message) : AuthResult.Fail(message));
        }

        /// <summary>
        /// Cadastro com e-mail (obrigatório). VPS: o e-mail vai para o servidor. Backend local
        /// (testes/offline forçado): valida as mesmas regras e cria a conta só no PC.
        /// </summary>
        public void RegisterAsync(string email, string username, string password, string confirmPassword, Action<AuthResult> done)
        {
            if (_auth is IEmailAccountBackend emailAuth) { emailAuth.RegisterAsync(email, username, password, confirmPassword, r => done?.Invoke(r)); return; }
            bool ok = Register(email, username, password, confirmPassword, out var account, out string message);
            done?.Invoke(ok ? AuthResult.Success(account, message) : AuthResult.Fail(message));
        }

        public bool Register(string email, string username, string password, string confirmPassword, out LocalAccountRecord account, out string message)
        {
            if (_auth is IEmailAccountBackend emailAuth)
                return emailAuth.Register(email, username, password, confirmPassword, out account, out message);
            account = null;
            message = AccountInputRules.ValidateRegistration(email, username, password, confirmPassword);
            if (message != null) return false;
            return _auth.Register(username, password, confirmPassword, out account, out message);
        }

        public void RememberAsync(LocalAccountRecord account, Action done = null)
        {
            if (account == null)
                throw new ArgumentNullException(nameof(account));
            if (AsyncAuth == null) { Remember(account); done?.Invoke(); return; }
            AsyncAuth.IssuePersistentSessionAsync(account, TimeSpan.FromDays(DurationDays), _utcNow(), credential =>
            {
                if (credential != null) _store.Save(credential);
                done?.Invoke();
            });
        }

        /// <summary>Lê a credencial salva sem validar (só para mostrar "Conectando como …").</summary>
        public bool TryPeekStoredSession(out AuthSessionCredential credential) => _store.TryLoad(out credential);

        public void TryResumeAsync(Action<AuthResult> done)
        {
            if (!_store.TryLoad(out var credential)) { done?.Invoke(AuthResult.Fail("Nenhuma sessão persistente.")); return; }
            if (!credential.TryGetExpiresAtUtc(out DateTime expiresAtUtc) || expiresAtUtc <= _utcNow())
            {
                Forget(credential.AccountId);
                done?.Invoke(AuthResult.Fail("Sessão expirada."));
                return;
            }

            Action<AuthResult> finish = r =>
            {
                if (r == null || !r.Ok)
                {
                    Forget(credential.AccountId);
                    done?.Invoke(r ?? AuthResult.Fail("Sessão inválida."));
                    return;
                }
                done?.Invoke(r);
            };

            if (AsyncAuth != null) { AsyncAuth.TryAuthenticateWithSessionAsync(credential, finish); return; }
            bool ok = _auth.TryAuthenticateWithSession(credential, out var account, out string message);
            finish(ok ? AuthResult.Success(account, message) : AuthResult.Fail(message));
        }

        public bool Login(string username, string password, out LocalAccountRecord account, out string message)
        {
            return _auth.Login(username, password, out account, out message);
        }

        public bool Register(
            string username,
            string password,
            string confirmPassword,
            out LocalAccountRecord account,
            out string message)
        {
            return _auth.Register(username, password, confirmPassword, out account, out message);
        }

        public LocalJsonSaveRepository CreateSaveRepositoryForAccount(LocalAccountRecord account)
        {
            return _auth.CreateSaveRepositoryForAccount(account);
        }

        /// <summary>
        /// Logout completo: esquece a sessão de 30 dias e, se o backend tiver sessão
        /// de jogo (VPS), envia os saves pendentes e encerra a sessão no servidor.
        /// </summary>
        public void SignOut(string accountId = null)
        {
            Forget(accountId);
            (_auth as IAccountSessionLifecycle)?.SignOut();
        }

        public bool ChangePassword(
            string username,
            string currentPassword,
            string newPassword,
            string confirmNewPassword,
            out LocalAccountRecord account,
            out string message)
        {
            bool ok = _auth.ChangePassword(
                username, currentPassword, newPassword, confirmNewPassword, out account, out message);
            if (ok && account != null)
            {
                if (_store.TryLoad(out var cred) &&
                    string.Equals(cred.AccountId, account.AccountId, StringComparison.Ordinal))
                {
                    _store.Clear();
                }
            }

            return ok;
        }
    }
}
