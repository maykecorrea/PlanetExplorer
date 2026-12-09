using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

/// <summary>
/// Motor de auto-atualização do próprio Portal Planet Discover.
/// - Consulta primeiro o manifesto CDN `portal-version.json` na release `portal-latest` (sem rate limit de API)
///   e faz fallback para a GitHub Releases API caso o JSON ainda não exista.
/// - Compara versão semântica estrita (remote > local) para nunca gerar loop de downgrade/reinstalação.
/// - Baixa com progresso em tempo real, valida SHA-256 (quando disponível), aplica silenciosamente e reabre o Portal.
/// - Preserva 100% intactos os jogos baixados (%LOCALAPPDATA%\PlanetDiscoverGames ou pasta customizada)
///   e todas as configurações do usuário (portal_settings.json).
/// </summary>
public sealed class PortalSelfUpdater
{
    private static readonly Regex SemVerRegex = new(@"(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?", RegexOptions.Compiled);
    private const long MinValidPackageBytes = 256 * 1024; // 256 KB mínimo de sanidade

    private readonly HttpClient _http;

    public PortalSelfUpdater(HttpClient http)
    {
        _http = http;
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
        string repo = string.IsNullOrWhiteSpace(catalog.PortalRepo) ? "maykecorrea/PlanetExplorer" : catalog.PortalRepo.Trim();
        string tag = string.IsNullOrWhiteSpace(catalog.PortalReleaseTag) ? "portal-latest" : catalog.PortalReleaseTag.Trim();
        long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        PortalReleaseInfo? info = await TryFetchVersionJsonAsync(repo, tag, ts, ct)
            ?? await TryFetchFromGitHubApiAsync(repo, tag, ct);

        if (info == null || string.IsNullOrWhiteSpace(info.Version))
            return null;

        if (!IsNewerVersion(info.Version, localVersion))
            return null;

        if (string.IsNullOrWhiteSpace(info.SetupUrl))
            info.SetupUrl = $"https://github.com/{repo}/releases/download/{tag}/PlanetDiscoverPortalSetup.exe";
        if (string.IsNullOrWhiteSpace(info.PortableUrl))
            info.PortableUrl = $"https://github.com/{repo}/releases/download/{tag}/PlanetDiscoverPortal-win64-portable.zip";

        return info;
    }

    private async Task<PortalReleaseInfo?> TryFetchVersionJsonAsync(string repo, string tag, long ts, CancellationToken ct)
    {
        try
        {
            string url = $"https://github.com/{repo}/releases/download/{tag}/portal-version.json?t={ts}";
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;
            string json = await resp.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<PortalReleaseInfo>(json);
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
            string apiUrl = $"https://api.github.com/repos/{repo}/releases/tags/{tag}";
            using var resp = await _http.GetAsync(apiUrl, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            string title = root.TryGetProperty("name", out var nProp) ? (nProp.GetString() ?? "") : "";
            var parsed = ParseVersion(title);
            if (parsed == null) return null;

            var info = new PortalReleaseInfo
            {
                Version = $"{parsed.Major}.{parsed.Minor}.{parsed.Build}",
                ReleasedAt = root.TryGetProperty("published_at", out var pProp) ? (pProp.GetString() ?? "") : ""
            };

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
                }
            }

            return info;
        }
        catch
        {
            return null;
        }
    }

    public async Task DownloadAndInstallAsync(
        PortalReleaseInfo release,
        string localVersion,
        Action<PortalUpdateSnapshot> onState,
        Action requestAppShutdown,
        CancellationToken ct)
    {
        string baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        bool useSetup = IsInstalledViaSetup(baseDir);

        string downloadUrl = useSetup ? release.SetupUrl : release.PortableUrl;
        string expectedSha = useSetup ? release.SetupSha256 : release.PortableSha256;
        long expectedSize = useSetup ? release.SetupSize : release.PortableSize;
        string ext = useSetup ? ".exe" : ".zip";

        var snap = new PortalUpdateSnapshot
        {
            State = "downloading",
            LocalVersion = localVersion,
            RemoteVersion = release.Version,
            DownloadUrl = downloadUrl,
            TotalBytes = expectedSize,
            StatusText = $"Baixando Portal Planet Discover v{release.Version}..."
        };
        onState(Clone(snap));

        string tempRoot = Path.Combine(Path.GetTempPath(), "PlanetDiscoverPortalUpdate");
        Directory.CreateDirectory(tempRoot);
        string safeVer = Regex.Replace(release.Version, @"[^0-9A-Za-z._-]", "_");
        string finalPkg = Path.Combine(tempRoot, $"PlanetDiscoverPortal-{safeVer}{ext}");
        string partPkg = finalPkg + ".part";

        try
        {
            if (File.Exists(partPkg)) File.Delete(partPkg);
            if (File.Exists(finalPkg)) File.Delete(finalPkg);

            string busted = downloadUrl.Contains('?')
                ? $"{downloadUrl}&t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}"
                : $"{downloadUrl}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

            using var resp = await _http.GetAsync(busted, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();

            long totalBytes = resp.Content.Headers.ContentLength ?? expectedSize;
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
                throw new InvalidOperationException("Pacote de atualização do Portal incompleto ou inválido.");

            if (!string.IsNullOrWhiteSpace(expectedSha))
            {
                snap.StatusText = "Verificando integridade SHA-256 do Portal...";
                snap.ProgressPercent = 99.5;
                onState(Clone(snap));

                string actualSha = await ComputeSha256Async(partPkg, ct);
                if (!string.Equals(actualSha, expectedSha.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Falha na verificação SHA-256 do instalador do Portal.");
            }

            File.Move(partPkg, finalPkg, overwrite: true);

            snap.State = "installing";
            snap.ProgressPercent = 100.0;
            snap.StatusText = $"Aplicando Portal v{release.Version} e reiniciando...";
            onState(Clone(snap));

            if (useSetup)
            {
                LaunchSilentInnoInstaller(finalPkg, baseDir);
            }
            else
            {
                LaunchPortableSelfUpdate(finalPkg, tempRoot, safeVer, baseDir);
            }

            // Pequena pausa para o WebView2 exibir o status antes de encerrar e liberar os arquivos para o instalador.
            await Task.Delay(350, CancellationToken.None);
            requestAppShutdown();
        }
        catch (OperationCanceledException)
        {
            TryDeleteQuietly(partPkg);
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
            TryDeleteQuietly(partPkg);
            snap.State = "error";
            snap.StatusText = "Não foi possível auto-atualizar o Portal agora.";
            snap.ErrorMessage = ex.Message;
            onState(Clone(snap));
        }
    }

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
