using System;
using System.Globalization;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Credencial de sessão persistente no dispositivo. Nunca contém a senha.
    /// Hoje o Token é um valor aleatório de 32 bytes; o mesmo campo poderá
    /// carregar o token de sessão da API da VPS sem mudar a UI de login.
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
    /// (incluindo o token de sessão da API da VPS) pluga neste contrato.
    /// </summary>
    public interface ISessionStore
    {
        void Save(AuthSessionCredential credential);
        bool TryLoad(out AuthSessionCredential credential);
        void Clear();
    }

    /// <summary>
    /// Autenticação de contas. A implementação local usa o banco em disco;
    /// a futura implementação da API da VPS entra no mesmo contrato, sem tocar na UI.
    /// </summary>
    public interface IAccountBackend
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

namespace PlanetDiscover.Backend
{
    /// <summary>Resultado de login/cadastro/retomada assíncronos.</summary>
    public sealed class AuthResult
    {
        public bool Ok;
        public LocalAccountRecord Account;
        public string Message;

        public static AuthResult Success(LocalAccountRecord account, string message) =>
            new AuthResult { Ok = true, Account = account, Message = message };

        public static AuthResult Fail(string message) => new AuthResult { Ok = false, Message = message };
    }

    /// <summary>
    /// Versão assíncrona (callbacks na thread principal) de <see cref="IAccountBackend"/> para
    /// backends de rede: a UI nunca congela esperando o servidor. Backends locais não precisam
    /// implementar — a fachada <see cref="PersistentAuthSession"/> embrulha a API síncrona.
    /// </summary>
    /// <summary>
    /// Backend cuja conta exige e-mail no cadastro (VPS). E-mail = identidade estável da conta
    /// (compras/Steam no futuro); o login aceita e-mail ou usuário.
    /// </summary>
    public interface IEmailAccountBackend
    {
        bool Register(string email, string username, string password, string confirmPassword, out LocalAccountRecord account, out string message);
        void RegisterAsync(string email, string username, string password, string confirmPassword, Action<AuthResult> done);
    }

    /// <summary>
    /// Conta online sem e-mail (criada antes do e-mail obrigatório): o jogo pede o e-mail
    /// depois do login até ele ser salvo. O e-mail só pode ser definido uma vez.
    /// </summary>
    public interface IAccountEmailLinking
    {
        bool NeedsEmail { get; }
        void SetEmailAsync(string email, Action<AuthResult> done);
        bool SetEmail(string email, out string message);
    }

    public interface IAsyncAccountBackend
    {
        void LoginAsync(string username, string password, Action<AuthResult> done);
        void RegisterAsync(string username, string password, string confirmPassword, Action<AuthResult> done);
        void IssuePersistentSessionAsync(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc, Action<AuthSessionCredential> done);
        void TryAuthenticateWithSessionAsync(AuthSessionCredential credential, Action<AuthResult> done);
    }
}
