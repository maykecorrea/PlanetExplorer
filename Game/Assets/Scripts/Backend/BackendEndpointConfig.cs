using System;
using System.IO;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    [Serializable]
    public sealed class ServerConfigFileDto
    {
        public string apiBaseUrl;
        public string distributionChannel;
    }

    /// <summary>
    /// Resolve automaticamente o endpoint da API Online do Planet Discover (PvP, Cloud Save,
    /// Autenticação de Key Criptografada, Vozes ElevenLabs e Verificação de Versão) no cliente
    /// Desktop Instalável (Windows x64 / Linux / Steam):
    /// 1. Variável de ambiente PLANET_DISCOVER_API_URL
    /// 2. Arquivo opcional server_config.json ao lado do executável (.exe / .x86_64)
    /// 3. Padrão oficial de produção na VPS: https://167-172-205-195.sslip.io (nginx + Let's Encrypt → :4180)
    /// O acesso direto http://167.172.205.195:4180 continua aberto no servidor como fallback
    /// (ferramentas, curl, builds antigos); o cliente usa HTTPS — o projeto não permite HTTP
    /// (PlayerSettings insecureHttpOption = 0). Para usar o fallback, aponte
    /// PLANET_DISCOVER_API_URL/server_config.json para ele e libere HTTP no projeto.
    /// </summary>
    public static class BackendEndpointConfig
    {
        public const string CurrentClientVersion = "1.0.0";
        public const string DefaultProductionApiUrl = "https://167-172-205-195.sslip.io";
        public const string FallbackHttpApiUrl = "http://167.172.205.195:4180";
        public const string DefaultDownloadPortalUrl = "http://167.172.205.195:4174";

        private static string _cachedApiUrl;

        public static string ResolveApiBaseUrl(bool forceRefresh = false)
        {
            if (!forceRefresh && !string.IsNullOrEmpty(_cachedApiUrl))
                return _cachedApiUrl;

            string envUrl = Environment.GetEnvironmentVariable("PLANET_DISCOVER_API_URL");
            if (!string.IsNullOrWhiteSpace(envUrl))
            {
                _cachedApiUrl = NormalizeUrl(envUrl);
                return _cachedApiUrl;
            }

            try
            {
                string rootDir = Directory.GetParent(Application.dataPath)?.FullName;
                if (!string.IsNullOrEmpty(rootDir))
                {
                    string cfgPath = Path.Combine(rootDir, "server_config.json");
                    if (File.Exists(cfgPath))
                    {
                        string raw = File.ReadAllText(cfgPath);
                        var dto = JsonUtility.FromJson<ServerConfigFileDto>(raw);
                        if (dto != null && !string.IsNullOrWhiteSpace(dto.apiBaseUrl))
                        {
                            _cachedApiUrl = UpgradeLegacyInsecureDefault(NormalizeUrl(dto.apiBaseUrl));
                            return _cachedApiUrl;
                        }
                    }
                }
            }
            catch
            {
                // Fallback seguro para a VPS oficial
            }

            _cachedApiUrl = DefaultProductionApiUrl;
            return _cachedApiUrl;
        }

        public static string GetBuildPlatformLabel()
        {
#if UNITY_STANDALONE_WIN
            return "WIN64 · STEAM READY";
#elif UNITY_STANDALONE_LINUX
            return "LINUX64 · STEAM DECK READY";
#elif UNITY_STANDALONE_OSX
            return "MACOS";
#else
            return "DESKTOP AAA";
#endif
        }

        public static string UpgradeLegacyInsecureDefault(string normalizedUrl)
        {
            if (string.Equals(normalizedUrl, FallbackHttpApiUrl, StringComparison.OrdinalIgnoreCase))
                return DefaultProductionApiUrl;
            return normalizedUrl;
        }

        private static string NormalizeUrl(string url)
        {
            return url.Trim().TrimEnd('/');
        }
    }
}
