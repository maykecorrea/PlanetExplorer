using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    [Serializable] public sealed class VpsAccountDto { public string accountId; public string username; public string displayName; public string email; public string createdAt; public bool isPremium; public string premiumUntil; }

    [Serializable]
    public sealed class VpsAuthResponseDto
    {
        public bool ok;
        public string error;
        public string message;
        public string code;
        public int retryAfterSec;
        public VpsAccountDto account;
        public string token;
        public string expiresAt;
        public bool remember;
        public bool deleted;
    }

    /// <summary>Metadados indexáveis na VPS para isolamento por campanha (CampaignId) e listagem sem decifrar o conteúdo.</summary>
    [Serializable]
    public sealed class VpsSaveMetaDto
    {
        public string campaignId;
        public string accountId;
        public string heroName;
        public int heroLevel;
        public string locationLabel;
        public string sceneName;
        public string slotKind;
        public string savedAtIso;
    }

    /// <summary>gems = manifesto de engastes em texto (validado pela VPS); o content segue cifrado.</summary>
    [Serializable] public sealed class VpsSaveDataDto { public string format; public string content; public PlanetDiscover.Core.Items.GemLoadoutManifest gems; public string gemsVenue; }

    [Serializable]
    public sealed class VpsSaveSummaryDto
    {
        public string slot;
        public int version;
        public int sizeBytes;
        public string updatedAt;
        public string campaignId;
        public string heroName;
        public int heroLevel;
        public string locationLabel;
        public string sceneName;
        public string slotKind;
        public string clientSavedAt;
    }

    [Serializable]
    public sealed class VpsCheckpointHistoryDto
    {
        public int id;
        public string campaignId;
        public string slot;
        public int version;
        public string locationLabel;
        public string sceneName;
        public string heroName;
        public int heroLevel;
        public string createdAt;
    }

    [Serializable]
    public sealed class VpsSaveResponseDto
    {
        public bool ok;
        public string error;
        public string code;
        public string slot;
        public int version;
        public string updatedAt;
        public string campaignId;
        public VpsSaveDataDto data;
        public int serverVersion;
        public string serverUpdatedAt;
        public string serverCampaignId;
        public List<VpsSaveSummaryDto> saves = new List<VpsSaveSummaryDto>();
        public List<VpsCheckpointHistoryDto> checkpoints = new List<VpsCheckpointHistoryDto>();
    }

    [Serializable] internal sealed class VpsRegisterBody { public string email; public string username; public string password; public string displayName; public bool remember30d; }
    /// <summary>login = e-mail ou usuário; username repete o valor para servidores antigos.</summary>
    [Serializable] internal sealed class VpsLoginBody { public string login; public string username; public string password; public bool remember30d; }
    [Serializable] internal sealed class VpsSetEmailBody { public string email; }
    [Serializable] internal sealed class VpsRememberBody { public bool remember30d; }
    [Serializable] internal sealed class VpsLogoutBody { public bool all; }
    [Serializable] internal sealed class VpsDeleteAccountBody { public string password; }
    [Serializable] internal sealed class VpsChangePasswordBody { public string currentPassword; public string newPassword; public bool remember30d; }
    [Serializable] internal sealed class VpsForgotPasswordBody { public string login; public string email; }
    [Serializable] internal sealed class VpsResetPasswordBody { public string login; public string email; public string code; public string newPassword; }
    [Serializable] internal sealed class VpsPutSaveBody { public VpsSaveDataDto data; public int baseVersion; public VpsSaveMetaDto meta; public bool autoCheckpoint; }
    /// <summary>Formato legado (sem manifesto de gemas): JsonUtility não serializa null, então o campo some só com outro DTO.</summary>
    [Serializable] internal sealed class VpsLegacySaveDataDto { public string format; public string content; }
    [Serializable] internal sealed class VpsPutMetaOnlySaveBody { public VpsLegacySaveDataDto data; public int baseVersion; public VpsSaveMetaDto meta; public bool autoCheckpoint; }
    [Serializable] internal sealed class VpsPutLegacySaveBody { public VpsLegacySaveDataDto data; public int baseVersion; }
    [Serializable] internal sealed class VpsDeleteSaveBody { public int baseVersion; }
    [Serializable] internal sealed class VpsResolveCheckpointBody { public string campaignId; }

    /// <summary>Resultado tipado de uma chamada: status HTTP + DTO (nunca expõe o token em log).</summary>
    public sealed class VpsResult<T> where T : class
    {
        public int Status;
        public T Body;
        public bool IsNetworkFailure => Status == 0;
        public bool ShouldFallbackOffline => Status == 0 || Status >= 500;
        public bool Ok => Status >= 200 && Status < 300 && Body != null;
    }

    /// <summary>
    /// Cliente das rotas /api/account/* da VPS (SQLite + argon2id no servidor).
    /// Base URL vem de BackendEndpointConfig (env PLANET_DISCOVER_API_URL, server_config.json, padrão da VPS).
    /// </summary>
    public sealed class VpsAccountApiClient
    {
        /// <summary>
        /// Timeout de login, cadastro, sessão e logout (segundos).
        /// 15 s comporta DNS sslip.io + handshake TLS Brasil→EUA + hash argon2id sob oscilação de rede
        /// sem abortar com 499 antes do servidor concluir o cadastro.
        /// </summary>
        public const int AuthTimeoutSeconds = 15;
        public const int SaveTimeoutSeconds = 20;
        public const string SaveFormat = "pd-raw-v1";

        private readonly string _baseUrl;
        private readonly IVpsHttpTransport _http;

        public VpsAccountApiClient(string baseUrl, IVpsHttpTransport transport)
        {
            _baseUrl = (baseUrl ?? BackendEndpointConfig.DefaultProductionApiUrl).Trim().TrimEnd('/');
            _http = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        public string BaseUrl => _baseUrl;
        public IVpsHttpTransport Transport => _http;

        private VpsHttpRequest Req(string method, string path, string token = null, object body = null)
        {
            return new VpsHttpRequest
            {
                Method = method,
                Url = _baseUrl + path,
                BearerToken = token,
                JsonBody = body != null ? JsonUtility.ToJson(body) : null
            };
        }

        private static VpsResult<T> Parse<T>(VpsHttpResponse r) where T : class
        {
            var result = new VpsResult<T> { Status = r != null ? r.Status : 0 };
            if (r != null && r.Status > 0 && !string.IsNullOrEmpty(r.Body))
            {
                try { result.Body = JsonUtility.FromJson<T>(r.Body); }
                catch { result.Body = null; }
            }
            return result;
        }

        /// <summary>
        /// Envia uma chamada de autenticação. blocking=true só para testes/compatibilidade
        /// (API síncrona); o jogo usa blocking=false e recebe o callback na thread principal.
        /// </summary>
        private void Auth(VpsHttpRequest req, bool blocking, Action<VpsResult<VpsAuthResponseDto>> cb)
        {
            if (blocking)
            {
                cb?.Invoke(Parse<VpsAuthResponseDto>(_http.SendBlocking(req, AuthTimeoutSeconds)));
                return;
            }
            _http.SendAsync(req, AuthTimeoutSeconds, r => cb?.Invoke(Parse<VpsAuthResponseDto>(r)));
        }

        public void Register(string email, string username, string password, bool remember30d, bool blocking, Action<VpsResult<VpsAuthResponseDto>> cb) =>
            Auth(Req("POST", "/api/account/register", null,
                new VpsRegisterBody { email = email, username = username, password = password, displayName = username, remember30d = remember30d }), blocking, cb);

        /// <param name="identifier">E-mail ou usuário.</param>
        public void Login(string identifier, string password, bool remember30d, bool blocking, Action<VpsResult<VpsAuthResponseDto>> cb) =>
            Auth(Req("POST", "/api/account/login", null,
                new VpsLoginBody { login = identifier, username = identifier, password = password, remember30d = remember30d }), blocking, cb);

        public void ValidateSession(string token, bool blocking, Action<VpsResult<VpsAuthResponseDto>> cb) =>
            Auth(Req("GET", "/api/account/session", token), blocking, cb);

        public void RefreshSession(string token, bool remember30d, bool blocking, Action<VpsResult<VpsAuthResponseDto>> cb) =>
            Auth(Req("POST", "/api/account/session/refresh", token, new VpsRememberBody { remember30d = remember30d }), blocking, cb);

        public void ChangePassword(string token, string currentPassword, string newPassword, bool remember30d, bool blocking,
            Action<VpsResult<VpsAuthResponseDto>> cb) =>
            Auth(Req("POST", "/api/account/change-password", token,
                new VpsChangePasswordBody { currentPassword = currentPassword, newPassword = newPassword, remember30d = remember30d }), blocking, cb);

        /// <summary>Conta antiga sem e-mail: define o e-mail uma vez (POST /api/account/email).</summary>
        public void SetEmail(string token, string email, bool blocking, Action<VpsResult<VpsAuthResponseDto>> cb) =>
            Auth(Req("POST", "/api/account/email", token, new VpsSetEmailBody { email = email }), blocking, cb);

        public void LogoutAsync(string token, Action<VpsResult<VpsAuthResponseDto>> onDone = null) =>
            Auth(Req("POST", "/api/account/logout", token, new VpsLogoutBody()), false, onDone);

        /// <summary>Exclui permanentemente a conta autenticada (DELETE /api/account).</summary>
        public void DeleteAccountAsync(string token, string password, Action<VpsResult<VpsAuthResponseDto>> onDone = null) =>
            Auth(Req("DELETE", "/api/account", token, new VpsDeleteAccountBody { password = password ?? string.Empty }), false, onDone);

        public void ForgotPasswordAsync(string emailOrLogin, Action<VpsResult<VpsAuthResponseDto>> onDone)
        {
            string clean = (emailOrLogin ?? string.Empty).Trim();
            Auth(Req("POST", "/api/account/forgot-password", null,
                new VpsForgotPasswordBody { login = clean, email = clean.Contains("@") ? clean : string.Empty }), false, onDone);
        }

        public void ResetPasswordAsync(string emailOrLogin, string code, string newPassword, Action<VpsResult<VpsAuthResponseDto>> onDone)
        {
            string clean = (emailOrLogin ?? string.Empty).Trim();
            Auth(Req("POST", "/api/account/reset-password", null,
                new VpsResetPasswordBody
                {
                    login = clean,
                    email = clean.Contains("@") ? clean : string.Empty,
                    code = (code ?? string.Empty).Trim(),
                    newPassword = newPassword ?? string.Empty
                }), false, onDone);
        }

        // ---------------- saves & checkpoints ----------------
        private static string SlotPath(string slot) => "/api/account/saves/" + Uri.EscapeDataString(slot ?? string.Empty);

        public void ListSavesAsync(string token, Action<VpsResult<VpsSaveResponseDto>> onDone, string campaignIdFilter = null)
        {
            string path = string.IsNullOrWhiteSpace(campaignIdFilter)
                ? "/api/account/saves"
                : "/api/account/saves?campaignId=" + Uri.EscapeDataString(campaignIdFilter.Trim());
            _http.SendAsync(Req("GET", path, token), SaveTimeoutSeconds, r => onDone?.Invoke(Parse<VpsSaveResponseDto>(r)));
        }

        public void GetSaveAsync(string token, string slot, Action<VpsResult<VpsSaveResponseDto>> onDone, string expectedCampaignId = null)
        {
            string path = SlotPath(slot);
            if (!string.IsNullOrWhiteSpace(expectedCampaignId))
                path += "?campaignId=" + Uri.EscapeDataString(expectedCampaignId.Trim());
            _http.SendAsync(Req("GET", path, token), SaveTimeoutSeconds, r => onDone?.Invoke(Parse<VpsSaveResponseDto>(r)));
        }

        public void ListCheckpointsAsync(string token, string campaignIdFilter, Action<VpsResult<VpsSaveResponseDto>> onDone)
        {
            string path = string.IsNullOrWhiteSpace(campaignIdFilter)
                ? "/api/account/checkpoints"
                : "/api/account/checkpoints?campaignId=" + Uri.EscapeDataString(campaignIdFilter.Trim());
            _http.SendAsync(Req("GET", path, token), SaveTimeoutSeconds, r => onDone?.Invoke(Parse<VpsSaveResponseDto>(r)));
        }

        public void ResolveCheckpointAsync(string token, string campaignId, Action<VpsResult<VpsSaveResponseDto>> onDone)
        {
            _http.SendAsync(
                Req("POST", "/api/account/saves/resolve-checkpoint", token, new VpsResolveCheckpointBody { campaignId = campaignId ?? string.Empty }),
                SaveTimeoutSeconds,
                r => onDone?.Invoke(Parse<VpsSaveResponseDto>(r)));
        }

        private VpsHttpRequest PutReq(
            string token,
            string slot,
            string rawContent,
            int baseVersion,
            PlanetDiscover.Core.Items.GemLoadoutManifest gems,
            VpsSaveMetaDto meta,
            bool autoCheckpoint)
        {
            if (gems == null && meta == null)
            {
                return Req("PUT", SlotPath(slot), token, new VpsPutLegacySaveBody
                {
                    data = new VpsLegacySaveDataDto { format = SaveFormat, content = rawContent },
                    baseVersion = baseVersion
                });
            }
            if (gems == null)
            {
                return Req("PUT", SlotPath(slot), token, new VpsPutMetaOnlySaveBody
                {
                    data = new VpsLegacySaveDataDto { format = SaveFormat, content = rawContent },
                    baseVersion = baseVersion,
                    meta = meta,
                    autoCheckpoint = autoCheckpoint
                });
            }
            return Req("PUT", SlotPath(slot), token, new VpsPutSaveBody
            {
                data = new VpsSaveDataDto { format = SaveFormat, content = rawContent, gems = gems, gemsVenue = PlanetDiscover.Core.Items.GemWorkbenchAccess.VenueId(PlanetDiscover.Core.Items.GemWorkbenchAccess.LastMutationVenue) },
                baseVersion = baseVersion,
                meta = meta,
                autoCheckpoint = autoCheckpoint
            });
        }

        /// <summary>
        /// O manifesto de gemas e os metadados de campanha são opcionais em servidores antigos:
        /// se a VPS recusar (422 invalid_gem_sockets, 413, 400 invalid_data), o save é reenviado uma vez
        /// no formato legado para nunca bloquear o salvamento.
        /// </summary>
        internal static bool ShouldRetryWithoutGems(VpsHttpResponse r) =>
            r != null && (r.Status == 422 || r.Status == 413 || (r.Status == 400 && !string.IsNullOrEmpty(r.Body) && r.Body.Contains("invalid_data")));

        private static PlanetDiscover.Core.Items.GemLoadoutManifest BuildGems(string rawContent, string slot)
        {
            var m = GemSaveManifestBuilder.TryBuildFromRaw(rawContent, slot);
            return m != null && m.heroes != null && m.heroes.Count > 0 ? m : null;
        }

        public void PutSaveAsync(
            string token,
            string slot,
            string rawContent,
            int baseVersion,
            Action<VpsResult<VpsSaveResponseDto>> onDone,
            VpsSaveMetaDto meta = null,
            bool autoCheckpoint = false)
        {
            var gems = BuildGems(rawContent, slot);
            _http.SendAsync(PutReq(token, slot, rawContent, baseVersion, gems, meta, autoCheckpoint), SaveTimeoutSeconds, r =>
            {
                if ((gems != null || meta != null) && ShouldRetryWithoutGems(r))
                {
                    _http.SendAsync(PutReq(token, slot, rawContent, baseVersion, null, null, false), SaveTimeoutSeconds,
                        r2 => onDone?.Invoke(Parse<VpsSaveResponseDto>(r2)));
                    return;
                }
                onDone?.Invoke(Parse<VpsSaveResponseDto>(r));
            });
        }

        public VpsResult<VpsSaveResponseDto> PutSaveBlocking(
            string token,
            string slot,
            string rawContent,
            int baseVersion,
            int timeoutSeconds,
            VpsSaveMetaDto meta = null,
            bool autoCheckpoint = false)
        {
            var gems = BuildGems(rawContent, slot);
            var r = _http.SendBlocking(PutReq(token, slot, rawContent, baseVersion, gems, meta, autoCheckpoint), timeoutSeconds);
            if ((gems != null || meta != null) && ShouldRetryWithoutGems(r))
                r = _http.SendBlocking(PutReq(token, slot, rawContent, baseVersion, null, null, false), timeoutSeconds);
            return Parse<VpsSaveResponseDto>(r);
        }

        public void DeleteSaveAsync(string token, string slot, int baseVersion, Action<VpsResult<VpsSaveResponseDto>> onDone) =>
            _http.SendAsync(Req("DELETE", SlotPath(slot), token, new VpsDeleteSaveBody { baseVersion = baseVersion }), SaveTimeoutSeconds,
                r => onDone?.Invoke(Parse<VpsSaveResponseDto>(r)));

        // ---------------- portal dashboard & compras ----------------
        public void PostGameProfileAsync(string token, VpsGameProfilePayload payload, Action<VpsResult<VpsGameProfileSyncResponseDto>> onDone = null)
        {
            if (string.IsNullOrEmpty(token) || payload == null) return;
            _http.SendAsync(Req("POST", "/api/account/game-profile", token, payload), SaveTimeoutSeconds,
                r => onDone?.Invoke(Parse<VpsGameProfileSyncResponseDto>(r)));
        }

        public void ClaimPortalEntitlementsAsync(string token, Action<VpsResult<VpsClaimEntitlementsResponseDto>> onDone)
        {
            if (string.IsNullOrEmpty(token)) return;
            _http.SendAsync(Req("POST", "/api/account/entitlements/claim", token, new VpsLogoutBody()), SaveTimeoutSeconds,
                r => onDone?.Invoke(Parse<VpsClaimEntitlementsResponseDto>(r)));
        }
    }
}
