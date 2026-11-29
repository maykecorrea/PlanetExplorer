using System;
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
    /// </summary>
    public sealed class VpsAccountBackend : IAccountBackend, IAccountSessionLifecycle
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
        internal string CurrentPlayTokenForTests => _playToken;

        private LocalAccountDatabaseService Db => _local.Database;

        // ------------------------------------------------------------------
        public bool Login(string username, string password, out LocalAccountRecord account, out string message)
        {
            account = null;
            string cleanUser = (username ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanUser) || string.IsNullOrEmpty(password))
            {
                message = "Informe seu Login e Senha para entrar.";
                return false;
            }

            var r = _api.Login(cleanUser, password, remember30d: false);
            if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
            {
                account = AcceptRemote(cleanUser, password, r.Body, remembered: false);
                message = $"Bem-vindo de volta, {account.Username}! Conta e saves carregados da VPS.";
                return true;
            }

            if (r.ShouldFallbackOffline)
                return LoginOffline(cleanUser, password, out account, out message);

            if (r.Status == 429)
            {
                message = $"Muitas tentativas. Aguarde {Math.Max(1, r.Body?.retryAfterSec ?? 60)}s e tente de novo.";
                return false;
            }

            // 401: pode ser conta criada só neste PC antes da VPS → migra para o banco da VPS.
            if (r.Status == 401 && Db.VerifyLocalPassword(cleanUser, password))
            {
                var local = Db.FindAccountByUsername(cleanUser);
                if (local != null && string.IsNullOrEmpty(local.RemoteAccountId))
                {
                    if (password.Length < MinPasswordLength)
                    {
                        if (!_local.Login(cleanUser, password, out account, out message)) return false;
                        ClearPlaySession();
                        LastModeMessage = "local";
                        message = $"Entrou na conta local. Troque a senha (mín. {MinPasswordLength}) para salvar na VPS.";
                        return true;
                    }

                    var reg = _api.Register(local.Username, password, remember30d: false);
                    if (reg.Ok && reg.Body.ok && !string.IsNullOrEmpty(reg.Body.token))
                    {
                        account = AcceptRemote(local.Username, password, reg.Body, remembered: false);
                        message = $"Conta '{account.Username}' enviada para a VPS. Seus saves agora ficam na nuvem.";
                        return true;
                    }
                    if (reg.ShouldFallbackOffline)
                        return LoginOffline(cleanUser, password, out account, out message);
                    if (reg.Status == 409)
                    {
                        message = $"O login '{local.Username}' já pertence a outra conta na VPS. Crie outro login.";
                        return false;
                    }
                }
            }

            message = !string.IsNullOrEmpty(r.Body?.error) ? r.Body.error : "Login ou senha incorretos.";
            return false;
        }

        private bool LoginOffline(string user, string password, out LocalAccountRecord account, out string message)
        {
            if (!_local.Login(user, password, out account, out message))
            {
                message = "Servidor offline e conta não encontrada neste PC. Tente de novo com internet.";
                return false;
            }
            ClearPlaySession();
            LastModeMessage = "offline";
            message = $"Modo offline: entrou como {account.Username}. Os saves sobem para a VPS no próximo login online.";
            return true;
        }

        // ------------------------------------------------------------------
        public bool Register(string username, string password, string confirmPassword, out LocalAccountRecord account, out string message)
        {
            account = null;
            string cleanUser = (username ?? string.Empty).Trim();
            if (cleanUser.Length < 3 || cleanUser.Length > 24)
            {
                message = "Login inválido: use entre 3 e 24 caracteres.";
                return false;
            }
            if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            {
                message = $"Senha muito curta: digite pelo menos {MinPasswordLength} caracteres.";
                return false;
            }
            if (confirmPassword != null && !string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                message = LocalAccountDatabaseService.PasswordMismatchMessage;
                return false;
            }

            var existingLocal = Db.FindAccountByUsername(cleanUser);
            if (existingLocal != null && !Db.VerifyLocalPassword(cleanUser, password))
            {
                message = $"O login '{cleanUser}' já existe neste PC! Use a aba ENTRAR.";
                return false;
            }

            var r = _api.Register(cleanUser, password, remember30d: false);
            if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
            {
                account = AcceptRemote(cleanUser, password, r.Body, remembered: false);
                message = $"Conta '{account.Username}' criada no banco da VPS! Saves sincronizados na nuvem.";
                return true;
            }

            if (r.ShouldFallbackOffline)
            {
                if (existingLocal != null)
                {
                    message = $"O login '{cleanUser}' já existe neste PC! Use a aba ENTRAR.";
                    return false;
                }
                if (!_local.Register(cleanUser, password, confirmPassword, out account, out message)) return false;
                ClearPlaySession();
                LastModeMessage = "offline";
                message = $"Servidor offline: conta '{cleanUser}' criada neste PC. Ela sobe para a VPS no próximo login online.";
                return true;
            }

            if (r.Status == 429)
            {
                message = "Muitos cadastros seguidos. Aguarde e tente de novo.";
                return false;
            }
            message = !string.IsNullOrEmpty(r.Body?.error) ? r.Body.error : "Não foi possível criar a conta.";
            return false;
        }

        private LocalAccountRecord AcceptRemote(string username, string password, VpsAuthResponseDto body, bool remembered)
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

        // ------------------------------------------------------------------
        public AuthSessionCredential IssuePersistentSession(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            bool isActiveOnline = IsOnline && string.Equals(_activeLocalAccountId, account.AccountId, StringComparison.Ordinal);
            if (isActiveOnline)
            {
                var r = _api.RefreshSession(_playToken, remember30d: true);
                if (r.Ok && r.Body.ok && !string.IsNullOrEmpty(r.Body.token))
                {
                    _playToken = r.Body.token;
                    return new AuthSessionCredential
                    {
                        AccountId = account.AccountId,
                        DisplayName = string.IsNullOrEmpty(account.DisplayName) ? account.Username : account.DisplayName,
                        Token = TokenPrefix + r.Body.token,
                        ExpiresAtIso = NormalizeIso(r.Body.expiresAt, nowUtc, lifetime)
                    };
                }
                if (r.Status == 401) HandleUnauthorized();
            }
            // Offline ou conta só local: token local (validado pelo banco do PC).
            return _local.IssuePersistentSession(account, lifetime, nowUtc);
        }

        private static string NormalizeIso(string serverIso, DateTime nowUtc, TimeSpan lifetime)
        {
            if (!string.IsNullOrEmpty(serverIso) &&
                DateTime.TryParse(serverIso, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out DateTime parsed))
                return parsed.ToString("yyyy-MM-ddTHH:mm:ssZ");
            DateTime baseUtc = nowUtc.Kind == DateTimeKind.Utc ? nowUtc : nowUtc.ToUniversalTime();
            return baseUtc.Add(lifetime).ToString("yyyy-MM-ddTHH:mm:ssZ");
        }

        public bool TryAuthenticateWithSession(AuthSessionCredential credential, out LocalAccountRecord account, out string message)
        {
            account = null;
            if (credential == null || string.IsNullOrEmpty(credential.Token) || string.IsNullOrEmpty(credential.AccountId))
            {
                message = "Sessão inválida.";
                return false;
            }
            if (!credential.Token.StartsWith(TokenPrefix, StringComparison.Ordinal))
                return _local.TryAuthenticateWithSession(credential, out account, out message);

            string token = credential.Token.Substring(TokenPrefix.Length);
            var local = Db.FindAccountById(credential.AccountId);
            if (local == null)
            {
                message = "Conta da sessão não encontrada neste PC.";
                return false;
            }

            var r = _api.ValidateSession(token);
            if (r.Ok && r.Body.ok)
            {
                Db.ActivateAccount(local);
                account = Db.FindAccountById(credential.AccountId) ?? local;
                _playToken = token;
                _activeLocalAccountId = account.AccountId;
                LastModeMessage = "online";
                HookQuit();
                MaybeSlideSession(account, credential, r.Body.expiresAt);
                message = $"Bem-vindo de volta, {account.Username}! Conta e saves carregados da VPS.";
                return true;
            }

            if (r.ShouldFallbackOffline)
            {
                // Sem servidor: a validade local (expiresAt) já foi checada pela fachada.
                Db.ActivateAccount(local);
                account = Db.FindAccountById(credential.AccountId) ?? local;
                _playToken = token; // tenta sincronizar quando a rede voltar
                _activeLocalAccountId = account.AccountId;
                LastModeMessage = "offline";
                HookQuit();
                message = $"Modo offline: entrou como {account.Username}.";
                return true;
            }

            message = r.Status == 401 ? "Sessão expirada ou revogada. Entre de novo." : "Sessão inválida.";
            return false;
        }

        /// <summary>Renova a sessão de 30 dias quando faltam menos de 15 dias (token rotacionado e salvo no cofre).</summary>
        private void MaybeSlideSession(LocalAccountRecord account, AuthSessionCredential old, string serverExpiresAt)
        {
            if (!DateTime.TryParse(serverExpiresAt, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out DateTime exp))
                return;
            if (exp - _utcNow() > TimeSpan.FromDays(15)) return;
            var r = _api.RefreshSession(_playToken, remember30d: true);
            if (!r.Ok || !r.Body.ok || string.IsNullOrEmpty(r.Body.token)) return;
            _playToken = r.Body.token;
            _store.Save(new AuthSessionCredential
            {
                AccountId = account.AccountId,
                DisplayName = old.DisplayName,
                Token = TokenPrefix + r.Body.token,
                ExpiresAtIso = NormalizeIso(r.Body.expiresAt, _utcNow(), TimeSpan.FromDays(PersistentAuthSession.DurationDays))
            });
        }

        public void InvalidatePersistentSession(string accountId)
        {
            // Revoga no servidor o token de 30 dias guardado no cofre (se for da VPS).
            if (_store.TryLoad(out var cred) && cred != null &&
                (string.IsNullOrEmpty(accountId) || string.Equals(cred.AccountId, accountId, StringComparison.Ordinal)) &&
                !string.IsNullOrEmpty(cred.Token) && cred.Token.StartsWith(TokenPrefix, StringComparison.Ordinal))
            {
                string token = cred.Token.Substring(TokenPrefix.Length);
                if (string.Equals(token, _playToken, StringComparison.Ordinal))
                {
                    // O token salvo é a sessão de jogo atual: ela continua até o logout (SignOut).
                    // Só deixa de ser "lembrada" → não será retomada no próximo boot.
                }
                else
                {
                    _api.LogoutAsync(token);
                }
            }
            if (!string.IsNullOrEmpty(accountId))
                _local.InvalidatePersistentSession(accountId);
        }

        public void SignOut()
        {
            if (_sync.Repository != null)
            {
                try { _sync.FlushBlocking(3); } catch { /* sem rede */ }
            }
            if (!string.IsNullOrEmpty(_playToken))
                _api.LogoutAsync(_playToken);
            ClearPlaySession();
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
                // Sem sessão: entra com a senha atual só para trocar.
                var login = _api.Login(local.Username, currentPassword, remember30d: false);
                if (login.ShouldFallbackOffline) { message = "Sem conexão com a VPS. Conecte-se para trocar a senha."; return false; }
                if (!login.Ok || !login.Body.ok) { message = "Senha atual incorreta."; return false; }
                token = login.Body.token;
            }

            var r = _api.ChangePassword(token, currentPassword, newPassword, remember30d: false);
            if (r.ShouldFallbackOffline) { message = "Sem conexão com a VPS. Conecte-se para trocar a senha."; return false; }
            if (!r.Ok || !r.Body.ok)
            {
                message = r.Status == 401 ? "Senha atual incorreta." : (r.Body?.error ?? "Não foi possível trocar a senha.");
                return false;
            }

            // Servidor revogou TODAS as sessões; a nova sessão de jogo segue válida.
            account = Db.UpsertRemoteMirrorAccount(local.Username, newPassword, local.RemoteAccountId, local.DisplayName);
            _local.InvalidatePersistentSession(account.AccountId);
            if (tokenIsForThisAccount && IsOnline) _playToken = r.Body.token;
            else _api.LogoutAsync(r.Body.token);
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
                try { _sync.FlushBlocking(4); } catch { /* sair sem travar */ }
            };
        }
    }
}
