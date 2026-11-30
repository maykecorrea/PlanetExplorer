using System.Text.RegularExpressions;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Regras de cadastro/login iguais às do servidor (Server/account_store.mjs), validadas
    /// no cliente antes de enviar para mostrar o erro exato na hora (PT-BR).
    /// E-mail = identidade estável da conta (compras/Steam no futuro); Usuário = nome no jogo.
    /// </summary>
    public static class AccountInputRules
    {
        public const int UsernameMinLength = 3;
        public const int UsernameMaxLength = 24;
        public const int PasswordMinLength = 6;
        public const int PasswordMaxLength = 128;
        public const int EmailMaxLength = 254;

        public const string EmailRequiredMessage = "Informe seu e-mail para criar a conta.";
        public const string EmailInvalidMessage = "E-mail inválido. Exemplo: nome@exemplo.com";
        public const string UsernameInvalidMessage =
            "Usuário inválido: use 3 a 24 letras, números, espaço, _ . - (o e-mail vai no campo E-MAIL).";
        public const string PasswordInvalidMessage = "Senha muito curta: use de 6 a 128 caracteres.";
        public const string LoginMissingMessage = "Informe seu e-mail ou usuário e a senha para entrar.";

        private static readonly Regex UsernameRegex = new Regex(@"^[\p{L}\p{N}_.\- ]{3,24}$", RegexOptions.CultureInvariant);
        private static readonly Regex EmailRegex = new Regex(
            @"^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?)+$",
            RegexOptions.CultureInvariant);

        public static string NormalizeEmail(string raw) => (raw ?? string.Empty).Trim().ToLowerInvariant();

        public static bool LooksLikeEmail(string identifier) => !string.IsNullOrEmpty(identifier) && identifier.Contains("@");

        /// <returns>Mensagem de erro, ou null se o e-mail é válido.</returns>
        public static string ValidateEmail(string email)
        {
            string clean = NormalizeEmail(email);
            if (clean.Length == 0) return EmailRequiredMessage;
            if (clean.Length > EmailMaxLength || !EmailRegex.IsMatch(clean)) return EmailInvalidMessage;
            return null;
        }

        public static string ValidateUsername(string username)
        {
            string clean = (username ?? string.Empty).Trim();
            return UsernameRegex.IsMatch(clean) ? null : UsernameInvalidMessage;
        }

        public static string ValidatePassword(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < PasswordMinLength || password.Length > PasswordMaxLength)
                return PasswordInvalidMessage;
            return null;
        }

        /// <summary>Ordem igual à do servidor: e-mail, usuário, senha, confirmação.</summary>
        public static string ValidateRegistration(string email, string username, string password, string confirmPassword)
        {
            return ValidateEmail(email)
                   ?? ValidateUsername(username)
                   ?? ValidatePassword(password)
                   ?? (confirmPassword != null && confirmPassword != password ? LocalAccountDatabaseService.PasswordMismatchMessage : null);
        }

        public static string ValidateLogin(string identifier, string password)
        {
            if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrEmpty(password)) return LoginMissingMessage;
            return null;
        }
    }
}
