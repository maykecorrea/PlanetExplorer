using System;
using System.IO;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Login automático SOMENTE para playtest automatizado local.
    /// Só habilita quando PLANET_DISCOVER_API_URL aponta para 127.0.0.1 ou localhost (nunca produção, nunca
    /// server_config.json) e PD_TEST_USER + PD_TEST_PASS_FILE (caminho de um arquivo com a senha) estão definidos.
    /// A senha vem de arquivo para não aparecer em ambiente/linha de comando e nunca é escrita em log.
    /// </summary>
    public static class TestAutoLogin
    {
        public const string EnvApiUrl = "PLANET_DISCOVER_API_URL";
        public const string EnvUser = "PD_TEST_USER";
        public const string EnvPassFile = "PD_TEST_PASS_FILE";

        public static bool IsLocalApiUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
            // Host exato — "localhost.evil.com" ou "127.0.0.1.evil.com" NÃO passam.
            return string.Equals(uri.Host, "127.0.0.1", StringComparison.Ordinal)
                   || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Resolve credenciais a partir do ambiente real. Devolve false (com motivo) se desabilitado.</summary>
        public static bool TryGetCredentials(out string user, out string password, out string reason)
        {
            return TryGetCredentials(
                Environment.GetEnvironmentVariable(EnvApiUrl),
                Environment.GetEnvironmentVariable(EnvUser),
                Environment.GetEnvironmentVariable(EnvPassFile),
                File.ReadAllText, out user, out password, out reason);
        }

        public static bool TryGetCredentials(string apiUrl, string userVar, string passFileVar,
            Func<string, string> readFile, out string user, out string password, out string reason)
        {
            user = null;
            password = null;
            if (string.IsNullOrWhiteSpace(userVar) && string.IsNullOrWhiteSpace(passFileVar))
            {
                reason = "disabled";
                return false;
            }
            if (!IsLocalApiUrl(apiUrl))
            {
                reason = "bloqueado: PLANET_DISCOVER_API_URL não é 127.0.0.1/localhost";
                return false;
            }
            if (string.IsNullOrWhiteSpace(userVar) || string.IsNullOrWhiteSpace(passFileVar))
            {
                reason = "PD_TEST_USER e PD_TEST_PASS_FILE são obrigatórios juntos";
                return false;
            }
            string pass;
            try { pass = readFile(passFileVar.Trim()); }
            catch (Exception ex)
            {
                reason = "não foi possível ler PD_TEST_PASS_FILE (" + ex.GetType().Name + ")";
                return false;
            }
            pass = (pass ?? string.Empty).TrimEnd('\r', '\n');
            if (pass.Length == 0)
            {
                reason = "PD_TEST_PASS_FILE vazio";
                return false;
            }
            user = userVar.Trim();
            password = pass;
            reason = "ok";
            return true;
        }
    }
}
