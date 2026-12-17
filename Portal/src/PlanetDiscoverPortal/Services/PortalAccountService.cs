using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlanetDiscoverPortal.Services;

public sealed class PortalSessionFile
{
    [JsonPropertyName("token")] public string Token { get; set; } = "";
    [JsonPropertyName("expiresAt")] public string ExpiresAt { get; set; } = "";
    [JsonPropertyName("accountId")] public string AccountId { get; set; } = "";
    [JsonPropertyName("username")] public string Username { get; set; } = "";
}

public sealed class PortalApiResponse
{
    [JsonPropertyName("status")] public int Status { get; set; }
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("data")] public JsonElement Data { get; set; }
}

/// <summary>
/// Cliente oficial de Autenticação, Loja e Dashboard do Portal Launcher.
/// Comunica-se com as rotas /api/account/* e /api/store/* da VPS (SQLite WAL + argon2id),
/// persiste apenas o token de sessão em %LocalAppData%\PlanetDiscoverPortal\account_session.json
/// e nunca grava senhas em disco.
/// </summary>
public sealed class PortalAccountService
{
    public const string DefaultProductionApiUrl = "https://167-172-205-195.sslip.io";

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly HttpClient _http;
    private readonly string _sessionPath;
    private readonly string _apiBaseUrl;
    private PortalSessionFile? _session;

    public string ApiBaseUrl => _apiBaseUrl;
    public bool HasSavedToken => _session != null && !string.IsNullOrWhiteSpace(_session.Token);

    public PortalAccountService(PortalConfigStore configStore)
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PlanetDiscoverPortal/1.0");
        _sessionPath = Path.Combine(configStore.AppDataDir, "account_session.json");
        _apiBaseUrl = ResolveApiBaseUrl(configStore);
        _session = LoadSession();
    }

    private static string ResolveApiBaseUrl(PortalConfigStore configStore)
    {
        string? envUrl = Environment.GetEnvironmentVariable("PLANET_DISCOVER_API_URL");
        if (!string.IsNullOrWhiteSpace(envUrl))
            return envUrl.Trim().TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(configStore.Settings.ApiBaseUrl))
            return configStore.Settings.ApiBaseUrl.Trim().TrimEnd('/');
        return DefaultProductionApiUrl;
    }

    private PortalSessionFile? LoadSession()
    {
        try
        {
            if (!File.Exists(_sessionPath)) return null;
            var loaded = JsonSerializer.Deserialize<PortalSessionFile>(File.ReadAllText(_sessionPath));
            if (loaded == null || string.IsNullOrWhiteSpace(loaded.Token)) return null;
            return loaded;
        }
        catch
        {
            return null;
        }
    }

    private void SaveSession(PortalSessionFile? session)
    {
        _session = session;
        try
        {
            if (session == null || string.IsNullOrWhiteSpace(session.Token))
            {
                if (File.Exists(_sessionPath)) File.Delete(_sessionPath);
                return;
            }
            string? dir = Path.GetDirectoryName(_sessionPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_sessionPath, JsonSerializer.Serialize(session, JsonOpts));
        }
        catch { }
    }

    private void CaptureTokenFromAuthBody(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object) return;
        if (!body.TryGetProperty("token", out var tokProp)) return;
        string? tok = tokProp.GetString();
        if (string.IsNullOrWhiteSpace(tok)) return;

        string expires = body.TryGetProperty("expiresAt", out var expProp) ? (expProp.GetString() ?? "") : "";
        string accId = "";
        string username = "";
        if (body.TryGetProperty("account", out var acc) && acc.ValueKind == JsonValueKind.Object)
        {
            accId = acc.TryGetProperty("accountId", out var idP) ? (idP.GetString() ?? "") : "";
            username = acc.TryGetProperty("username", out var uP) ? (uP.GetString() ?? "") : "";
        }

        SaveSession(new PortalSessionFile
        {
            Token = tok,
            ExpiresAt = expires,
            AccountId = accId,
            Username = username,
        });
    }

    private async Task<PortalApiResponse> SendAsync(HttpMethod method, string path, object? payload = null, bool useAuth = false)
    {
        try
        {
            using var req = new HttpRequestMessage(method, _apiBaseUrl + path);
            if (useAuth && _session != null && !string.IsNullOrWhiteSpace(_session.Token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _session.Token);

            if (payload != null)
            {
                string json = JsonSerializer.Serialize(payload);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            using var res = await _http.SendAsync(req);
            int status = (int)res.StatusCode;
            string raw = await res.Content.ReadAsStringAsync();

            if (status == 401 && useAuth)
                SaveSession(null);

            JsonElement data = ParseJsonOrFallback(raw, status);
            bool ok = status >= 200 && status < 300 &&
                      (!data.TryGetProperty("ok", out var okProp) || okProp.ValueKind != JsonValueKind.False);

            return new PortalApiResponse { Status = status, Ok = ok, Data = data };
        }
        catch (TaskCanceledException)
        {
            return BuildNetworkError("Tempo limite excedido ao conectar com o servidor Planets Discover.");
        }
        catch (Exception)
        {
            return BuildNetworkError("Sem conexão com o servidor Planets Discover. Verifique sua internet e tente novamente.");
        }
    }

    private static PortalApiResponse BuildNetworkError(string message)
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            ok = false,
            code = "network_error",
            error = message
        }));
        return new PortalApiResponse
        {
            Status = 0,
            Ok = false,
            Data = doc.RootElement.Clone()
        };
    }

    private static JsonElement ParseJsonOrFallback(string raw, int status)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                using var doc = JsonDocument.Parse(raw);
                return doc.RootElement.Clone();
            }
            catch { }
        }
        using var fallback = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            ok = status >= 200 && status < 300,
            error = status >= 400 ? $"Erro HTTP {status}." : ""
        }));
        return fallback.RootElement.Clone();
    }

    public async Task<object> BuildAccountStatePayloadAsync()
    {
        if (!HasSavedToken)
        {
            return new
            {
                authenticated = false,
                apiBaseUrl = _apiBaseUrl,
                dashboard = (object?)null
            };
        }

        var dash = await GetDashboardAsync();
        if (dash.Ok)
        {
            return new
            {
                authenticated = true,
                apiBaseUrl = _apiBaseUrl,
                dashboard = dash.Data
            };
        }

        return new
        {
            authenticated = HasSavedToken,
            apiBaseUrl = _apiBaseUrl,
            offline = dash.Status == 0,
            dashboard = (object?)null
        };
    }

    public async Task<PortalApiResponse> LoginAsync(string login, string password, bool remember30d)
    {
        var res = await SendAsync(HttpMethod.Post, "/api/account/login", new
        {
            login,
            username = login,
            password,
            remember30d
        });
        if (res.Ok) CaptureTokenFromAuthBody(res.Data);
        return res;
    }

    public async Task<PortalApiResponse> RegisterAsync(string email, string username, string displayName, string password, bool remember30d)
    {
        var res = await SendAsync(HttpMethod.Post, "/api/account/register", new
        {
            email,
            username,
            displayName = string.IsNullOrWhiteSpace(displayName) ? username : displayName,
            password,
            remember30d
        });
        if (res.Ok) CaptureTokenFromAuthBody(res.Data);
        return res;
    }

    public async Task<PortalApiResponse> LogoutAsync(bool allDevices = false)
    {
        PortalApiResponse res = HasSavedToken
            ? await SendAsync(HttpMethod.Post, "/api/account/logout", new { all = allDevices }, useAuth: true)
            : new PortalApiResponse { Status = 200, Ok = true, Data = ParseJsonOrFallback("{\"ok\":true}", 200) };
        SaveSession(null);
        return res;
    }

    public Task<PortalApiResponse> ForgotPasswordAsync(string identifier)
    {
        string clean = (identifier ?? "").Trim();
        return SendAsync(HttpMethod.Post, "/api/account/forgot-password", new
        {
            login = clean,
            email = clean.Contains('@') ? clean : ""
        });
    }

    public Task<PortalApiResponse> ResetPasswordAsync(string identifier, string code, string newPassword)
    {
        string clean = (identifier ?? "").Trim();
        return SendAsync(HttpMethod.Post, "/api/account/reset-password", new
        {
            login = clean,
            email = clean.Contains('@') ? clean : "",
            code = (code ?? "").Trim(),
            newPassword
        });
    }

    public Task<PortalApiResponse> SetEmailAsync(string email) =>
        SendAsync(HttpMethod.Post, "/api/account/email", new { email }, useAuth: true);

    public async Task<PortalApiResponse> ChangePasswordAsync(string currentPassword, string newPassword, bool remember30d = true)
    {
        var res = await SendAsync(HttpMethod.Post, "/api/account/change-password", new
        {
            currentPassword,
            newPassword,
            remember30d
        }, useAuth: true);
        if (res.Ok) CaptureTokenFromAuthBody(res.Data);
        return res;
    }

    public Task<PortalApiResponse> GetDashboardAsync() =>
        SendAsync(HttpMethod.Get, "/api/account/dashboard", null, useAuth: true);

    public Task<PortalApiResponse> GetOrdersAsync(string deliveryFilter = "all") =>
        SendAsync(HttpMethod.Get, $"/api/account/orders?delivery={Uri.EscapeDataString(deliveryFilter)}", null, useAuth: true);

    public Task<PortalApiResponse> CheckoutStoreAsync(string sku, int quantity, string paymentMethod, string currency) =>
        SendAsync(HttpMethod.Post, "/api/store/checkout", new
        {
            sku,
            quantity,
            paymentMethod,
            currency
        }, useAuth: true);
}
