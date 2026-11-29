using System;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Orquestra emissão, validação, expiração e limpeza da sessão de 30 dias.
    /// A UI só fala com esta fachada — <see cref="IAuthSessionStore"/> e
    /// <see cref="IAccountAuthProvider"/> podem ser trocados (ex.: refresh
    /// token do Supabase) sem alterar o fluxo de login, o checkbox ou o logout.
    /// </summary>
    public sealed class PersistentAuthSession
    {
        public const int DurationDays = 30;

        private readonly IAuthSessionStore _store;
        private readonly IAccountAuthProvider _auth;
        private readonly Func<DateTime> _utcNow;

        public PersistentAuthSession(IAuthSessionStore store, IAccountAuthProvider auth, Func<DateTime> utcNow = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public IAuthSessionStore Store => _store;
        public IAccountAuthProvider Auth => _auth;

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
