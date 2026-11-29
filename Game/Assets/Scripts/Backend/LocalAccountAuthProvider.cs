using System;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Adaptador do banco local de contas para <see cref="IAccountAuthProvider"/>.
    /// Trocar por um provedor Supabase no futuro não altera a tela de login.
    /// </summary>
    public sealed class LocalAccountAuthProvider : IAccountAuthProvider
    {
        private readonly LocalAccountDatabaseService _db;

        public LocalAccountAuthProvider(LocalAccountDatabaseService db)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        public LocalAccountDatabaseService Database => _db;

        public bool Login(string username, string password, out LocalAccountRecord account, out string message)
        {
            return _db.LoginAccount(username, password, out account, out message);
        }

        public bool Register(
            string username,
            string password,
            string confirmPassword,
            out LocalAccountRecord account,
            out string message)
        {
            return _db.RegisterAccount(username, password, confirmPassword, out account, out message);
        }

        public AuthSessionCredential IssuePersistentSession(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc)
        {
            return _db.IssuePersistentLoginToken(account, lifetime, nowUtc);
        }

        public bool TryAuthenticateWithSession(
            AuthSessionCredential credential,
            out LocalAccountRecord account,
            out string message)
        {
            return _db.TryLoginWithPersistentToken(credential, out account, out message);
        }

        public void InvalidatePersistentSession(string accountId)
        {
            _db.ClearPersistentLoginToken(accountId);
        }

        public bool ChangePassword(
            string username,
            string currentPassword,
            string newPassword,
            string confirmNewPassword,
            out LocalAccountRecord account,
            out string message)
        {
            return _db.ChangePassword(username, currentPassword, newPassword, confirmNewPassword, out account, out message);
        }

        public LocalJsonSaveRepository CreateSaveRepositoryForAccount(LocalAccountRecord account)
        {
            return _db.CreateSaveRepositoryForAccount(account);
        }

        public LocalAccountRecord FindAccountById(string accountId)
        {
            return _db.FindAccountById(accountId);
        }
    }
}
