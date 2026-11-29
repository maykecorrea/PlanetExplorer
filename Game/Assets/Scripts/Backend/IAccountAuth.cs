using System;
using System.Globalization;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Credencial de sessão persistente no dispositivo. Nunca contém a senha.
    /// Hoje o Token é um valor aleatório de 32 bytes; o mesmo campo poderá
    /// carregar o refresh token do Supabase sem mudar a UI de login.
    /// </summary>
    [Serializable]
    public sealed class AuthSessionCredential
    {
        public string AccountId;
        public string DisplayName;
        public string Token;
        public string ExpiresAtIso;

        public bool TryGetExpiresAtUtc(out DateTime expiresAtUtc)
        {
            if (!string.IsNullOrWhiteSpace(ExpiresAtIso) &&
                DateTime.TryParse(
                    ExpiresAtIso,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out expiresAtUtc))
            {
                return true;
            }

            expiresAtUtc = DateTime.MinValue;
            return false;
        }
    }

    /// <summary>
    /// Persistência da credencial de sessão no dispositivo, sempre criptografada.
    /// A implementação local usa CryptoVault; um cofre ou keychain futuro
    /// (incluindo o refresh token do Supabase) pluga neste contrato.
    /// </summary>
    public interface IAuthSessionStore
    {
        void Save(AuthSessionCredential credential);
        bool TryLoad(out AuthSessionCredential credential);
        void Clear();
    }

    /// <summary>
    /// Autenticação de contas. A implementação local usa o banco em disco;
    /// a futura implementação Supabase entra no mesmo contrato, sem tocar na UI.
    /// </summary>
    public interface IAccountAuthProvider
    {
        bool Login(string username, string password, out LocalAccountRecord account, out string message);

        bool Register(
            string username,
            string password,
            string confirmPassword,
            out LocalAccountRecord account,
            out string message);

        AuthSessionCredential IssuePersistentSession(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc);

        bool TryAuthenticateWithSession(
            AuthSessionCredential credential,
            out LocalAccountRecord account,
            out string message);

        void InvalidatePersistentSession(string accountId);

        bool ChangePassword(
            string username,
            string currentPassword,
            string newPassword,
            string confirmNewPassword,
            out LocalAccountRecord account,
            out string message);

        LocalJsonSaveRepository CreateSaveRepositoryForAccount(LocalAccountRecord account);

        LocalAccountRecord FindAccountById(string accountId);
    }
}
