using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

/// <summary>
/// Motor blindado de auto-atualização do próprio Portal Planet Discover.
/// - Consulta primeiro o manifesto CDN `portal-version.json` na release `portal-latest` (sem rate limit de API)
///   e faz fallback para a GitHub Releases API e para releases imutáveis `portal-v*` caso o canal principal esteja degradado.
/// - Executa pré-verificação HTTP (HEAD / Range 0-0) antes de anunciar qualquer atualização — jamais oferece um 404 ao jogador.
/// - Compara versão semântica estrita (remote > local) para nunca gerar loop de downgrade/reinstalação.
/// - Baixa com retry automático para falhas transitórias (408/429/5xx), failover entre URLs imutáveis/espelho/pacote alternativo,
///   valida tamanho mínimo e SHA-256, aplica silenciosamente e reabre o Portal.
/// - Preserva 100% intactos os jogos baixados (%LOCALAPPDATA%\PlanetDiscoverGames ou pasta customizada)
///   e todas as configurações do usuário (portal_settings.json).
/// </summary>
public sealed class PortalSelfUpdater
{
    private static readonly Regex SemVerRegex = new(@"(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?", RegexOptions.Compiled);
    public const long MinValidPackageBytes = 256 * 1024; // 256 KB mínimo de sanidade
    private const int MaxAttemptsPerCandidate = 3;

    private readonly HttpClient _http;
    private readonly string _gitHubWebBase;
    private readonly string _gitHubApiBase;
    private readonly TimeSpan _retryBaseDelay;

    public sealed record VerifiedPackageResult(string PackagePath, bool UsedSetup, string SourceUrl);

    private sealed record DownloadCandidate(string Url, string ExpectedSha, long ExpectedSize, bool UseSetup, string Ext);

    public PortalSelfUpdater(
        HttpClient http,
        string? gitHubWebBaseUrl = null,
        string? gitHubApiBaseUrl = null,
        TimeSpan? retryBaseDelay = null)
    {
        _http = http;
        _gitHubWebBase = string.IsNullOrWhiteSpace(gitHubWebBaseUrl)
            ? "https://github.com"
            : gitHubWebBaseUrl.TrimEnd('/');
        _gitHubApiBase = string.IsNullOrWhiteSpace(gitHubApiBaseUrl)
            ? "https://api.github.com"
            : gitHubApiBaseUrl.TrimEnd('/');
        _retryBaseDelay = retryBaseDelay ?? TimeSpan.FromMilliseconds(1200);
    }

    public static Version? ParseVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var m = SemVerRegex.Match(raw);
        if (!m.Success) return null;
        int major = int.Parse(m.Groups[1].Value);
        int minor = int.Parse(m.Groups[2].Value);
        int patch = int.Parse(m.Groups[3].Value);
        int rev = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : 0;
        return new Version(major, minor, patch, rev);
    }

    public static bool IsNewerVersion(string? remoteRaw, string? localRaw)
    {
        var remote = ParseVersion(remoteRaw);
        var local = ParseVersion(localRaw) ?? new Version(0, 0, 0, 0);
        return remote != null && remote > local;
    }

    public static bool ShouldAutoUpgradeOnLaunch()
    {
        foreach (string arg in Environment.GetCommandLineArgs())
        {
            if (string.Equals(arg, "--skip-portal-update", StringComparison.OrdinalIgnoreCase))
                return false;
        }

        string baseDir = AppContext.BaseDirectory ?? "";
        if (baseDir.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}Debug", StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    public static bool IsInstalledViaSetup(string baseDir)
    {
        if (string.IsNullOrWhiteSpace(baseDir)) return true;
        if (File.Exists(Path.Combine(baseDir, "unins000.exe")))
            return true;

        string defaultInstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PlanetDiscoverPortal");
        string normalizedBase = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normalizedDefault = Path.GetFullPath(defaultInstallDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(normalizedBase, normalizedDefault, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<PortalReleaseInfo?> CheckForUpdateAsync(
        PortalCatalog catalog,
        string localVersion,
        CancellationToken ct)
    {
        string repo = string.IsNullOrWhiteSpace(catalog.PortalRepo) ? "maykecorrea/PlanetDiscover-Releases" : catalog.PortalRepo.Trim();
        string tag = string.IsNullOrWhiteSpace(catalog.PortalReleaseTag) ? "portal-latest" : catalog.PortalReleaseTag.Trim();
        long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // 1) Tenta o canal principal (portal-version.json -> fallback Releases API do tag)
        PortalReleaseInfo? info = await TryFetchVersionJsonAsync(repo, tag, ts, ct)
            ?? await TryFetchFromGitHubApiAsync(repo, tag, ct);

        if (info != null && !string.IsNullOrWhiteSpace(info.Version) && IsNewerVersion(info.Version, localVersion))
        {
            EnsureCanonicalUrls(info, repo, tag);
            if (await SelectHealthyReleaseAsync(info, ct))
                return info;
        }

        // 2) Auto-cura: se portal-latest estiver ausente ou com binários 404, busca a release imutável portal-v* mais recente e saudável
        PortalReleaseInfo? immutable = await TryFindLatestHealthyImmutableReleaseAsync(repo, localVersion, ct);
        if (immutable != null)
            return immutable;

        // 3) Nunca anunciar atualização quebrada/404 ao jogador
        return null;
    }

    private void EnsureCanonicalUrls(PortalReleaseInfo info, string repo, string latestTag)
    {
        string setupName = string.IsNullOrWhiteSpace(info.SetupFileName) ? "PlanetDiscoverPortalSetup.exe" : info.SetupFileName.Trim();
        string portableName = string.IsNullOrWhiteSpace(info.PortableFileName) ? "PlanetDiscoverPortal-win64-portable.zip" : info.PortableFileName.Trim();
        string versionTag = !string.IsNullOrWhiteSpace(info.ReleaseTag)
            ? info.ReleaseTag.Trim()
            : (!string.IsNullOrWhiteSpace(info.Version) ? $"portal-v{info.Version.Trim()}" : latestTag);

        string immutableSetup = $"{_gitHubWebBase}/{repo}/releases/download/{versionTag}/{setupName}";
        string latestSetup = $"{_gitHubWebBase}/{repo}/releases/download/{latestTag}/{setupName}";
        string immutablePortable = $"{_gitHubWebBase}/{repo}/releases/download/{versionTag}/{portableName}";
        string latestPortable = $"{_gitHubWebBase}/{repo}/releases/download/{latestTag}/{portableName}";

        if (string.IsNullOrWhiteSpace(info.SetupUrl))
            info.SetupUrl = immutableSetup;
        if (string.IsNullOrWhiteSpace(info.FallbackSetupUrl))
            info.FallbackSetupUrl = string.Equals(info.SetupUrl, latestSetup, StringComparison.OrdinalIgnoreCase)
                ? immutableSetup
                : latestSetup;

        if (string.IsNullOrWhiteSpace(info.PortableUrl))
            info.PortableUrl = immutablePortable;
        if (string.IsNullOrWhiteSpace(info.FallbackPortableUrl))
            info.FallbackPortableUrl = string.Equals(info.PortableUrl, latestPortable, StringComparison.OrdinalIgnoreCase)
                ? immutablePortable
                : latestPortable;
    }

    private async Task<bool> SelectHealthyReleaseAsync(PortalReleaseInfo info, CancellationToken ct)
    {
        bool setupOk = false;
        if (await ProbeAssetAvailabilityAsync(info.SetupUrl, ct))
        {
            setupOk = true;
        }
        else if (!string.IsNullOrWhiteSpace(info.FallbackSetupUrl) &&
                 !string.Equals(info.FallbackSetupUrl, info.SetupUrl, StringComparison.OrdinalIgnoreCase) &&
                 await ProbeAssetAvailabilityAsync(info.FallbackSetupUrl, ct))
        {
            // Promove o espelho saudável para URL principal
            (info.SetupUrl, info.FallbackSetupUrl) = (info.FallbackSetupUrl, info.SetupUrl);
            setupOk = true;
        }

        if (setupOk)
            return true;

        bool portableOk = false;
        if (await ProbeAssetAvailabilityAsync(info.PortableUrl, ct))
        {
            portableOk = true;
        }
        else if (!string.IsNullOrWhiteSpace(info.FallbackPortableUrl) &&
                 !string.Equals(info.FallbackPortableUrl, info.PortableUrl, StringComparison.OrdinalIgnoreCase) &&
                 await ProbeAssetAvailabilityAsync(info.FallbackPortableUrl, ct))
        {
            (info.PortableUrl, info.FallbackPortableUrl) = (info.FallbackPortableUrl, info.PortableUrl);
            portableOk = true;
        }

        return portableOk;
    }

    public async Task<bool> ProbeAssetAvailabilityAsync(string? url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        for (int attempt = 1; attempt <= 2; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            string probeUrl = AppendCacheBuster(url);
            try
            {
                using var headReq = new HttpRequestMessage(HttpMethod.Head, probeUrl);
                using var headResp = await _http.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, ct);

                if (IsPermanentMissingStatus(headResp.StatusCode))
                    return false;

                if (headResp.IsSuccessStatusCode)
                {
                    long? len = headResp.Content.Headers.ContentLength;
                    if (len.HasValue)
                        return len.Value >= MinValidPackageBytes;
                }

                if (headResp.StatusCode == HttpStatusCode.MethodNotAllowed || headResp.IsSuccessStatusCode)
                {
                    using var rangeReq = new HttpRequestMessage(HttpMethod.Get, probeUrl);
                    rangeReq.Headers.Range = new RangeHeaderValue(0, 0);
                    using var rangeResp = await _http.SendAsync(rangeReq, HttpCompletionOption.ResponseHeadersRead, ct);

                    if (IsPermanentMissingStatus(rangeResp.StatusCode))
                        return false;

                    if (rangeResp.StatusCode is HttpStatusCode.OK or HttpStatusCode.PartialContent)
                    {
                        long? totalLen = rangeResp.Content.Headers.ContentRange?.Length
                            ?? rangeResp.Content.Headers.ContentLength;
                        return !totalLen.HasValue || totalLen.Value >= MinValidPackageBytes;
                    }

                    if (!IsTransientStatus(rangeResp.StatusCode))
                        return false;
                }
                else if (!IsTransientStatus(headResp.StatusCode))
                {
                    return false;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                if (attempt >= 2)
                    return false;
            }

            if (attempt < 2 && _retryBaseDelay > TimeSpan.Zero)
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(600, _retryBaseDelay.TotalMilliseconds)), ct);
        }

        return false;
    }

    private async Task<PortalReleaseInfo?> TryFetchVersionJsonAsync(string repo, string tag, long ts, CancellationToken ct)
    {
        try
        {
            string url = $"{_gitHubWebBase}/{repo}/releases/download/{tag}/portal-version.json?t={ts}";
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;
            string json = await resp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<PortalReleaseInfo>(json);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<PortalReleaseInfo?> TryFetchVersionJsonByUrlAsync(string url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        try
        {
            using var resp = await _http.GetAsync(AppendCacheBuster(url), ct);
            if (!resp.IsSuccessStatusCode) return null;
            string json = await resp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<PortalReleaseInfo>(json);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<PortalReleaseInfo?> TryFetchFromGitHubApiAsync(string repo, string tag, CancellationToken ct)
    {
        try
        {
            string apiUrl = $"{_gitHubApiBase}/repos/{repo}/releases/tags/{tag}";
            using var resp = await _http.GetAsync(apiUrl, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            return await ParseReleaseElementAsync(doc.RootElement, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<PortalReleaseInfo?> TryFindLatestHealthyImmutableReleaseAsync(string repo, string localVersion, CancellationToken ct)
    {
        try
        {
            string apiUrl = $"{_gitHubApiBase}/repos/{repo}/releases?per_page=15";
            using var resp = await _http.GetAsync(apiUrl, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

            var candidates = new List<(Version Ver, PortalReleaseInfo Info)>();
            foreach (var rel in doc.RootElement.EnumerateArray())
            {
                if (rel.TryGetProperty("draft", out var dProp) && dProp.ValueKind == JsonValueKind.True)
                    continue;

                string tagName = rel.TryGetProperty("tag_name", out var tProp) ? (tProp.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(tagName) ||
                    string.Equals(tagName, "portal-latest", StringComparison.OrdinalIgnoreCase) ||
                    !tagName.StartsWith("portal-v", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var info = await ParseReleaseElementAsync(rel, ct);
                if (info == null || !IsNewerVersion(info.Version, localVersion))
                    continue;

                var parsedVer = ParseVersion(info.Version);
                if (parsedVer == null) continue;

                // Só considera releases imutáveis que tenham ao menos 1 binário de tamanho válido listado na API
                bool hasValidBinary =
                    (!string.IsNullOrWhiteSpace(info.SetupUrl) && (info.SetupSize == 0 || info.SetupSize >= MinValidPackageBytes)) ||
                    (!string.IsNullOrWhiteSpace(info.PortableUrl) && (info.PortableSize == 0 || info.PortableSize >= MinValidPackageBytes));
                if (!hasValidBinary) continue;

                candidates.Add((parsedVer, info));
            }

            foreach (var item in candidates.OrderByDescending(c => c.Ver).Take(5))
            {
                if (await SelectHealthyReleaseAsync(item.Info, ct))
                    return item.Info;
            }

            return null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<PortalReleaseInfo?> ParseReleaseElementAsync(JsonElement root, CancellationToken ct)
    {
        string tagName = root.TryGetProperty("tag_name", out var tProp) ? (tProp.GetString() ?? "") : "";
        string title = root.TryGetProperty("name", out var nProp) ? (nProp.GetString() ?? "") : "";
        var parsed = ParseVersion(tagName) ?? ParseVersion(title);
        if (parsed == null) return null;

        var info = new PortalReleaseInfo
        {
            Version = $"{parsed.Major}.{parsed.Minor}.{parsed.Build}",
            ReleaseTag = tagName,
            ReleasedAt = root.TryGetProperty("published_at", out var pProp) ? (pProp.GetString() ?? "") : ""
        };

        string? manifestAssetUrl = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out var an) ? (an.GetString() ?? "") : "";
                string dl = asset.TryGetProperty("browser_download_url", out var au) ? (au.GetString() ?? "") : "";
                long size = asset.TryGetProperty("size", out var asz) && asz.TryGetInt64(out long s) ? s : 0;

                if (name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase))
                {
                    info.SetupFileName = name;
                    info.SetupUrl = dl;
                    info.SetupSize = size;
                }
                else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    info.PortableFileName = name;
                    info.PortableUrl = dl;
                    info.PortableSize = size;
                }
                else if (string.Equals(name, "portal-version.json", StringComparison.OrdinalIgnoreCase))
                {
                    manifestAssetUrl = dl;
                }
            }
        }

        // Enriquece com SHA-256 oficial do portal-version.json da própria release imutável (preservando os URLs reais dos assets)
        if (!string.IsNullOrWhiteSpace(manifestAssetUrl))
        {
            var manifest = await TryFetchVersionJsonByUrlAsync(manifestAssetUrl, ct);
            if (manifest != null)
            {
                if (!string.IsNullOrWhiteSpace(manifest.SetupSha256)) info.SetupSha256 = manifest.SetupSha256;
                if (!string.IsNullOrWhiteSpace(manifest.PortableSha256)) info.PortableSha256 = manifest.PortableSha256;
                if (string.IsNullOrWhiteSpace(info.SetupUrl) && !string.IsNullOrWhiteSpace(manifest.SetupUrl)) info.SetupUrl = manifest.SetupUrl;
                if (string.IsNullOrWhiteSpace(info.PortableUrl) && !string.IsNullOrWhiteSpace(manifest.PortableUrl)) info.PortableUrl = manifest.PortableUrl;
                if (!string.IsNullOrWhiteSpace(manifest.FallbackSetupUrl)) info.FallbackSetupUrl = manifest.FallbackSetupUrl;
                if (!string.IsNullOrWhiteSpace(manifest.FallbackPortableUrl)) info.FallbackPortableUrl = manifest.FallbackPortableUrl;
            }
        }

        return info;
    }

    public async Task<VerifiedPackageResult> DownloadVerifiedPackageAsync(
        PortalReleaseInfo release,
        bool preferSetup,
        string tempRoot,
        string localVersion,
        Action<PortalUpdateSnapshot> onState,
        CancellationToken ct)
    {
        Directory.CreateDirectory(tempRoot);
        string safeVer = Regex.Replace(release.Version ?? "latest", @"[^0-9A-Za-z._-]", "_");

        var candidates = BuildDownloadCandidates(release, preferSetup);
        if (candidates.Count == 0)
            throw new InvalidOperationException("Nenhum link de download válido foi encontrado para esta atualização do Portal.");

        var snap = new PortalUpdateSnapshot
        {
            State = "downloading",
            LocalVersion = localVersion,
            RemoteVersion = release.Version ?? "",
            DownloadUrl = candidates[0].Url,
            TotalBytes = candidates[0].ExpectedSize,
            StatusText = $"Baixando Portal Planet Discover v{release.Version}..."
        };
        onState(Clone(snap));

        Exception? lastError = null;
        int missing404Count = 0;

        for (int cIdx = 0; cIdx < candidates.Count; cIdx++)
        {
            var candidate = candidates[cIdx];
            string finalPkg = Path.Combine(tempRoot, $"PlanetDiscoverPortal-{safeVer}{candidate.Ext}");
            string partPkg = finalPkg + ".part";

            snap.DownloadUrl = candidate.Url;
            snap.TotalBytes = candidate.ExpectedSize;

            for (int attempt = 1; attempt <= MaxAttemptsPerCandidate; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                TryDeleteQuietly(partPkg);

                try
                {
                    if (cIdx > 0 && attempt == 1)
                    {
                        snap.StatusText = $"Alternando para servidor espelho (v{release.Version})...";
                        snap.ProgressPercent = 0;
                        snap.DownloadedBytes = 0;
                        onState(Clone(snap));
                    }
                    else if (attempt > 1)
                    {
                        snap.StatusText = $"Reconectando download do Portal v{release.Version} (tentativa {attempt}/{MaxAttemptsPerCandidate})...";
                        onState(Clone(snap));
                    }

                    string busted = AppendCacheBuster(candidate.Url);
                    using var resp = await _http.GetAsync(busted, HttpCompletionOption.ResponseHeadersRead, ct);

                    if (IsPermanentMissingStatus(resp.StatusCode))
                    {
                        missing404Count++;
                        lastError = new HttpRequestException($"Arquivo indisponível neste espelho (HTTP {(int)resp.StatusCode}).", null, resp.StatusCode);
                        break; // Pula imediatamente para o próximo espelho/pacote sem insistir em 404
                    }

                    if (!resp.IsSuccessStatusCode)
                    {
                        lastError = new HttpRequestException($"Servidor respondeu HTTP {(int)resp.StatusCode}.", null, resp.StatusCode);
                        if (IsTransientStatus(resp.StatusCode) && attempt < MaxAttemptsPerCandidate)
                        {
                            await DelayRetryAsync(attempt, ct);
                            continue;
                        }
                        break;
                    }

                    long totalBytes = resp.Content.Headers.ContentLength ?? candidate.ExpectedSize;
                    snap.TotalBytes = totalBytes;

                    using (var netStream = await resp.Content.ReadAsStreamAsync(ct))
                    using (var fs = new FileStream(partPkg, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024, useAsync: true))
                    {
                        var buffer = new byte[128 * 1024];
                        long downloaded = 0;
                        var sw = Stopwatch.StartNew();
                        long lastReportMs = 0;

                        int read;
                        while ((read = await netStream.ReadAsync(buffer, ct)) > 0)
                        {
                            await fs.WriteAsync(buffer.AsMemory(0, read), ct);
                            downloaded += read;

                            long nowMs = sw.ElapsedMilliseconds;
                            if (nowMs - lastReportMs >= 120 || (totalBytes > 0 && downloaded >= totalBytes))
                            {
                                lastReportMs = nowMs;
                                double sec = Math.Max(0.1, sw.Elapsed.TotalSeconds);
                                snap.DownloadedBytes = downloaded;
                                snap.SpeedBytesPerSec = downloaded / sec;
                                snap.ProgressPercent = totalBytes > 0 ? Math.Min(99.0, downloaded * 100.0 / totalBytes) : 50.0;
                                snap.StatusText = $"Baixando atualização do Portal v{release.Version}...";
                                onState(Clone(snap));
                            }
                        }
                    }

                    ct.ThrowIfCancellationRequested();

                    var fi = new FileInfo(partPkg);
                    if (!fi.Exists || fi.Length < MinValidPackageBytes)
                    {
                        lastError = new InvalidOperationException("Pacote de atualização baixado incompleto ou corrompido.");
                        TryDeleteQuietly(partPkg);
                        if (attempt < MaxAttemptsPerCandidate)
                        {
                            await DelayRetryAsync(attempt, ct);
                            continue;
                        }
                        break;
                    }

                    if (!string.IsNullOrWhiteSpace(candidate.ExpectedSha))
                    {
                        snap.StatusText = "Verificando integridade SHA-256 do Portal...";
                        snap.ProgressPercent = 99.5;
                        onState(Clone(snap));

                        string actualSha = await ComputeSha256Async(partPkg, ct);
                        if (!string.Equals(actualSha, candidate.ExpectedSha.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            lastError = new InvalidOperationException("Falha na verificação de integridade SHA-256 do pacote.");
                            TryDeleteQuietly(partPkg);
                            break; // Tenta o próximo espelho/pacote
                        }
                    }

                    if (File.Exists(finalPkg)) File.Delete(finalPkg);
                    File.Move(partPkg, finalPkg, overwrite: true);
                    return new VerifiedPackageResult(finalPkg, candidate.UseSetup, candidate.Url);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    TryDeleteQuietly(partPkg);
                    throw;
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException)
                {
                    TryDeleteQuietly(partPkg);
                    lastError = ex;
                    if (attempt < MaxAttemptsPerCandidate)
                    {
                        await DelayRetryAsync(attempt, ct);
                        continue;
                    }
                    break;
                }
                catch (Exception ex)
                {
                    TryDeleteQuietly(partPkg);
                    lastError = ex;
                    break;
                }
            }
        }

        if (missing404Count == candidates.Count)
        {
            throw new InvalidOperationException(
                "A nova versão do Portal ainda está sendo sincronizada nos servidores. Você pode continuar jogando normalmente e tentar novamente em alguns minutos.");
        }

        throw new InvalidOperationException(
            lastError != null
                ? $"Falha ao baixar a atualização do Portal após tentar todos os espelhos ({lastError.Message}). Você pode continuar jogando normalmente."
                : "Não foi possível baixar a atualização do Portal agora. Você pode continuar jogando normalmente.");
    }

    public async Task DownloadAndInstallAsync(
        PortalReleaseInfo release,
        string localVersion,
        Action<PortalUpdateSnapshot> onState,
        Action requestAppShutdown,
        CancellationToken ct)
    {
        string baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        bool preferSetup = IsInstalledViaSetup(baseDir);
        string tempRoot = Path.Combine(Path.GetTempPath(), "PlanetDiscoverPortalUpdate");
        string safeVer = Regex.Replace(release.Version ?? "latest", @"[^0-9A-Za-z._-]", "_");

        var snap = new PortalUpdateSnapshot
        {
            State = "downloading",
            LocalVersion = localVersion,
            RemoteVersion = release.Version ?? "",
            DownloadUrl = preferSetup ? release.SetupUrl : release.PortableUrl,
            TotalBytes = preferSetup ? release.SetupSize : release.PortableSize,
            StatusText = $"Baixando Portal Planet Discover v{release.Version}..."
        };

        try
        {
            var verified = await DownloadVerifiedPackageAsync(
                release,
                preferSetup,
                tempRoot,
                localVersion,
                s =>
                {
                    snap = s;
                    onState(s);
                },
                ct);

            snap.State = "installing";
            snap.DownloadUrl = verified.SourceUrl;
            snap.ProgressPercent = 100.0;
            snap.StatusText = $"Aplicando Portal v{release.Version} e reiniciando...";
            onState(Clone(snap));

            if (verified.UsedSetup)
            {
                LaunchSilentInnoInstaller(verified.PackagePath, baseDir);
            }
            else
            {
                LaunchPortableSelfUpdate(verified.PackagePath, tempRoot, safeVer, baseDir);
            }

            // Pequena pausa para o WebView2 exibir o status antes de encerrar e liberar os arquivos para o instalador.
            await Task.Delay(350, CancellationToken.None);
            requestAppShutdown();
        }
        catch (OperationCanceledException)
        {
            snap.State = "available";
            snap.ProgressPercent = 0;
            snap.DownloadedBytes = 0;
            snap.SpeedBytesPerSec = 0;
            snap.StatusText = $"Nova versão v{release.Version} disponível.";
            snap.ErrorMessage = "";
            onState(Clone(snap));
        }
        catch (Exception ex)
        {
            snap.State = "error";
            snap.StatusText = "Não foi possível auto-atualizar o Portal agora.";
            snap.ErrorMessage = ex.Message;
            onState(Clone(snap));
        }
    }

    private static List<DownloadCandidate> BuildDownloadCandidates(PortalReleaseInfo release, bool preferSetup)
    {
        var raw = new List<DownloadCandidate>();
        void AddIfPresent(string? url, string sha, long size, bool useSetup, string ext)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            string trimmed = url.Trim();
            if (raw.Any(c => string.Equals(c.Url, trimmed, StringComparison.OrdinalIgnoreCase)))
                return;
            raw.Add(new DownloadCandidate(trimmed, sha ?? "", size, useSetup, ext));
        }

        if (preferSetup)
        {
            AddIfPresent(release.SetupUrl, release.SetupSha256, release.SetupSize, true, ".exe");
            AddIfPresent(release.FallbackSetupUrl, release.SetupSha256, release.SetupSize, true, ".exe");
            AddIfPresent(release.PortableUrl, release.PortableSha256, release.PortableSize, false, ".zip");
            AddIfPresent(release.FallbackPortableUrl, release.PortableSha256, release.PortableSize, false, ".zip");
        }
        else
        {
            AddIfPresent(release.PortableUrl, release.PortableSha256, release.PortableSize, false, ".zip");
            AddIfPresent(release.FallbackPortableUrl, release.PortableSha256, release.PortableSize, false, ".zip");
            AddIfPresent(release.SetupUrl, release.SetupSha256, release.SetupSize, true, ".exe");
            AddIfPresent(release.FallbackSetupUrl, release.SetupSha256, release.SetupSize, true, ".exe");
        }

        return raw;
    }

    private async Task DelayRetryAsync(int attempt, CancellationToken ct)
    {
        if (_retryBaseDelay <= TimeSpan.Zero) return;
        double ms = _retryBaseDelay.TotalMilliseconds * attempt;
        await Task.Delay(TimeSpan.FromMilliseconds(ms), ct);
    }

    private static string AppendCacheBuster(string url)
    {
        long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return url.Contains('?') ? $"{url}&t={ts}" : $"{url}?t={ts}";
    }

    private static bool IsPermanentMissingStatus(HttpStatusCode code)
        => code is HttpStatusCode.NotFound or HttpStatusCode.Gone;

    private static bool IsTransientStatus(HttpStatusCode code)
        => code is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout
            or HttpStatusCode.InternalServerError;

    private static void LaunchSilentInnoInstaller(string setupExePath, string targetDir)
    {
        string args =
            $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /CLOSEAPPLICATIONS /FORCECLOSEAPPLICATIONS /DIR=\"{targetDir}\"";
        Process.Start(new ProcessStartInfo
        {
            FileName = setupExePath,
            Arguments = args,
            UseShellExecute = true
        });
    }

    private static void LaunchPortableSelfUpdate(string zipPath, string tempRoot, string safeVer, string targetDir)
    {
        string stageDir = Path.Combine(tempRoot, $"stage-{safeVer}");
        if (Directory.Exists(stageDir))
            Directory.Delete(stageDir, recursive: true);
        ZipFile.ExtractToDirectory(zipPath, stageDir, overwriteFiles: true);

        int pid = Environment.ProcessId;
        string exePath = Path.Combine(targetDir, "PlanetDiscoverPortal.exe");
        string scriptPath = Path.Combine(tempRoot, "apply_portable_update.cmd");

        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine("setlocal");
        sb.AppendLine(":waitloop");
        sb.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>NUL | find /I \"{pid}\" >NUL");
        sb.AppendLine("if \"%ERRORLEVEL%\"==\"0\" (");
        sb.AppendLine("  timeout /t 1 /nobreak >NUL");
        sb.AppendLine("  goto waitloop");
        sb.AppendLine(")");
        sb.AppendLine($"robocopy \"{stageDir}\" \"{targetDir}\" /E /IS /IT /R:5 /W:1 /NFL /NDL /NJH /NJS >NUL");
        sb.AppendLine($"start \"\" \"{exePath}\"");
        sb.AppendLine($"rmdir /S /Q \"{stageDir}\" >NUL 2>&1");
        sb.AppendLine($"del /F /Q \"{zipPath}\" >NUL 2>&1");
        sb.AppendLine("(goto) 2>nul & del \"%~f0\"");

        File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/C \"\"{scriptPath}\"\"",
            WindowStyle = ProcessWindowStyle.Hidden,
            CreateNoWindow = true,
            UseShellExecute = false
        });
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
    {
        using var sha = SHA256.Create();
        await using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, useAsync: true);
        byte[] hash = await sha.ComputeHashAsync(fs, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void TryDeleteQuietly(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static PortalUpdateSnapshot Clone(PortalUpdateSnapshot s) => new()
    {
        State = s.State,
        LocalVersion = s.LocalVersion,
        RemoteVersion = s.RemoteVersion,
        DownloadUrl = s.DownloadUrl,
        ProgressPercent = s.ProgressPercent,
        DownloadedBytes = s.DownloadedBytes,
        TotalBytes = s.TotalBytes,
        SpeedBytesPerSec = s.SpeedBytesPerSec,
        StatusText = s.StatusText,
        ErrorMessage = s.ErrorMessage
    };
}
