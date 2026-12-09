using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

public sealed class PortalCoordinator
{
    private const string RemoteCatalogUrl = "https://raw.githubusercontent.com/maykecorrea/PlanetExplorer/main/Portal/catalog.json";

    private readonly HttpClient _http;
    private readonly PortalConfigStore _config;
    private readonly DeltaPatchEngine _patcher;
    private readonly Dictionary<string, DeltaManifest> _remoteManifests = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GameStateSnapshot> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CancellationTokenSource> _activeOps = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _portalUpdateCts;
    private DateTime _lastProgressPushUtc = DateTime.MinValue;

    public PortalCatalog Catalog { get; private set; } = new();
    public string LocalPortalVersion { get; }
    public string? RemotePortalUpdateUrl { get; private set; }
    public string? RemotePortalUpdateVersion { get; private set; }
    public PortalUpdateSnapshot PortalUpdate { get; } = new();

    public event Action<string, object>? OnEventToUi;
    public event Action? OnRequestAppShutdown;

    public PortalCoordinator()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PlanetDiscoverPortal/1.0");
        _config = new PortalConfigStore();
        _patcher = new DeltaPatchEngine(_http);
        LocalPortalVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        PortalUpdate.LocalVersion = LocalPortalVersion;
    }

    public async Task InitializeAsync()
    {
        Catalog = await LoadCatalogAsync();
        foreach (var game in Catalog.Games)
        {
            _states[game.Id] = BuildInitialState(game);
        }

        PushFullSnapshot();

        // Em paralelo: checa manifesto remoto de cada jogo disponível + auto-update do Portal
        var tasks = new List<Task> { CheckPortalSelfUpdateAsync() };
        foreach (var game in Catalog.Games)
        {
            if (string.Equals(game.Status, "available", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(game.ManifestUrl))
            {
                tasks.Add(RefreshGameRemoteStatusAsync(game));
            }
        }
        await Task.WhenAll(tasks);
    }

    public object GetFullSnapshotPayload()
    {
        return new
        {
            portalVersion = LocalPortalVersion,
            remotePortalUpdateVersion = RemotePortalUpdateVersion,
            remotePortalUpdateUrl = RemotePortalUpdateUrl,
            portalUpdate = PortalUpdate,
            catalog = Catalog,
            states = _states
        };
    }

    public async Task RefreshAllAsync()
    {
        Catalog = await LoadCatalogAsync();
        await CheckPortalSelfUpdateAsync();
        foreach (var game in Catalog.Games)
        {
            if (!_states.ContainsKey(game.Id))
                _states[game.Id] = BuildInitialState(game);
            if (string.Equals(game.Status, "available", StringComparison.OrdinalIgnoreCase))
                await RefreshGameRemoteStatusAsync(game);
        }
        PushFullSnapshot();
    }

    public async Task InstallOrUpdateGameAsync(string gameId, bool forceRepair = false)
    {
        // 1º: se o Portal tiver atualização pendente, obriga atualizar o Portal primeiro antes do jogo
        if (PortalUpdate.Available)
        {
            PushPortalUpdate();
            return;
        }
        var game = Catalog.Games.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game == null || !string.Equals(game.Status, "available", StringComparison.OrdinalIgnoreCase)) return;
        if (_activeOps.ContainsKey(gameId)) return;

        var cts = new CancellationTokenSource();
        _activeOps[gameId] = cts;
        var st = _states[gameId];
        st.ErrorMessage = "";

        try
        {
            st.State = "verifying";
            st.ProgressPercent = 0;
            st.StatusText = "Buscando manifesto de atualização no GitHub Releases...";
            PushGameState(st);

            var remote = await FetchRemoteManifestAsync(game.ManifestUrl, cts.Token);
            if (remote == null)
                throw new InvalidOperationException("Manifesto de versão ainda não publicado no GitHub Releases (aguarde o próximo build finalizar).");

            _remoteManifests[gameId] = remote;
            st.RemoteVersion = remote.Version;
            st.Changelog = remote.Changelog;
            st.ReleasedAt = remote.ReleasedAt;
            st.TotalGameBytes = remote.TotalBytes;

            string installDir = _config.GetGameInstallDir(game);
            st.InstallDir = installDir;

            var analyzeProgress = new Progress<(double pct, string msg)>(p =>
            {
                st.ProgressPercent = p.pct * 0.10;
                st.StatusText = p.msg;
                PushGameStateThrottled(st);
            });

            var plan = await _patcher.AnalyzeDeltaAsync(installDir, remote, forceRepair, analyzeProgress, cts.Token);
            st.DeltaDownloadBytes = plan.DownloadCompressedBytes;

            if (plan.FilesNeedingUpdate.Count == 0 && plan.ObsoleteRelativePaths.Count == 0)
            {
                st.State = "ready";
                st.InstalledVersion = remote.Version;
                st.ProgressPercent = 100;
                st.StatusText = $"Todos os {plan.FilesUpToDate} arquivos verificados — pronto para jogar!";
                PushGameState(st);
                return;
            }

            st.State = "downloading";
            st.StatusText = plan.ChunksReusedLocally > 0
                ? $"Atualização Delta: reaproveitando {plan.ChunksReusedLocally} blocos locais, baixando {FormatBytes(plan.DownloadCompressedBytes)}..."
                : $"Baixando instalação inicial ({FormatBytes(plan.DownloadCompressedBytes)})...";
            PushGameState(st);

            await _patcher.ApplyDeltaUpdateAsync(
                installDir,
                remote,
                plan,
                (pct, done, total, speed, etaSec, msg) =>
                {
                    st.ProgressPercent = pct;
                    st.DownloadedBytes = done;
                    st.DeltaDownloadBytes = total;
                    st.SpeedBytesPerSec = speed;
                    st.EtaSeconds = etaSec;
                    st.StatusText = msg;
                    PushGameStateThrottled(st);
                },
                cts.Token);

            st.State = "ready";
            st.InstalledVersion = remote.Version;
            st.ProgressPercent = 100;
            st.SpeedBytesPerSec = 0;
            st.EtaSeconds = 0;
            st.HasResumeData = false;
            st.ResumedBytes = 0;
            st.StatusText = $"Versão {remote.Version} instalada e validada (SHA-256).";
            PushGameState(st);
        }
        catch (OperationCanceledException)
        {
            string installDir = _config.GetGameInstallDir(game);
            _remoteManifests.TryGetValue(gameId, out var rem);
            long saved = DeltaPatchEngine.EstimateCachedResumeBytes(installDir, rem);
            st.State = IsGameInstalledLocally(game) ? "update_available" : "not_installed";
            st.SpeedBytesPerSec = 0;
            st.EtaSeconds = -1;
            st.HasResumeData = saved > 0;
            st.ResumedBytes = saved;
            if (saved > 0)
            {
                st.DownloadedBytes = saved;
                if (st.DeltaDownloadBytes > 0)
                    st.ProgressPercent = Math.Min(90.0, saved * 90.0 / st.DeltaDownloadBytes);
                long missing = Math.Max(0, st.DeltaDownloadBytes - saved);
                st.StatusText = $"Download pausado ({FormatBytes(saved)} salvos · faltam {FormatBytes(missing)}). Clique em Continuar para retomar.";
            }
            else
            {
                st.StatusText = "Download pausado / cancelado.";
            }
            PushGameState(st);
        }
        catch (Exception ex)
        {
            string installDir = _config.GetGameInstallDir(game);
            _remoteManifests.TryGetValue(gameId, out var rem);
            long saved = DeltaPatchEngine.EstimateCachedResumeBytes(installDir, rem);
            st.State = "error";
            st.SpeedBytesPerSec = 0;
            st.EtaSeconds = -1;
            st.HasResumeData = saved > 0;
            st.ResumedBytes = saved;
            st.ErrorMessage = saved > 0
                ? $"{ex.Message} ({FormatBytes(saved)} já baixados ficaram salvos — clique em Continuar para retomar)."
                : ex.Message;
            st.StatusText = saved > 0
                ? $"Interrompido com {FormatBytes(saved)} salvos — pronto para continuar."
                : "Falha na atualização.";
            PushGameState(st);
        }
        finally
        {
            _activeOps.Remove(gameId);
            cts.Dispose();
        }
    }

    public void CancelOperation(string gameId)
    {
        if (_activeOps.TryGetValue(gameId, out var cts))
            cts.Cancel();
    }

    public void LaunchGame(string gameId)
    {
        if (PortalUpdate.Available)
        {
            PushPortalUpdate();
            return;
        }
        var game = Catalog.Games.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game == null || !_states.TryGetValue(gameId, out var st)) return;

        string installDir = _config.GetGameInstallDir(game);
        var installed = DeltaPatchEngine.ReadInstalledManifest(installDir);
        string exeRel = !string.IsNullOrWhiteSpace(installed?.Executable) ? installed!.Executable : game.ExecutableRelativePath;
        string exeFull = Path.Combine(installDir, exeRel);

        if (!File.Exists(exeFull))
        {
            st.State = "not_installed";
            st.ErrorMessage = $"Executável não encontrado ({exeRel}). Clique em Instalar ou Reparar.";
            PushGameState(st);
            return;
        }

        try
        {
            var proc = Process.Start(new ProcessStartInfo
            {
                FileName = exeFull,
                WorkingDirectory = installDir,
                UseShellExecute = true
            });

            if (proc != null)
            {
                st.State = "playing";
                st.StatusText = $"{game.Title} em execução...";
                PushGameState(st);

                _ = Task.Run(async () =>
                {
                    try { await proc.WaitForExitAsync(); } catch { }
                    st.State = "ready";
                    st.StatusText = $"Versão {st.InstalledVersion} pronta para jogar.";
                    PushGameState(st);
                });
            }
        }
        catch (Exception ex)
        {
            st.ErrorMessage = $"Erro ao iniciar o jogo: {ex.Message}";
            PushGameState(st);
        }
    }

    public void OpenInstallFolder(string gameId)
    {
        var game = Catalog.Games.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game == null) return;
        string dir = _config.GetGameInstallDir(game);
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
    }

    public void ChangeInstallFolder(string gameId, string newDir)
    {
        var game = Catalog.Games.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game == null || string.IsNullOrWhiteSpace(newDir)) return;
        _config.SetGameInstallDir(gameId, newDir);
        _states[gameId] = BuildInitialState(game);
        _ = RefreshGameRemoteStatusAsync(game);
    }

    public void UninstallGame(string gameId)
    {
        var game = Catalog.Games.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game == null || _activeOps.ContainsKey(gameId)) return;

        string dir = _config.GetGameInstallDir(game);
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        catch (Exception ex)
        {
            if (_states.TryGetValue(gameId, out var stErr))
            {
                stErr.ErrorMessage = $"Não foi possível remover a pasta: {ex.Message}";
                PushGameState(stErr);
            }
            return;
        }

        _states[gameId] = BuildInitialState(game);
        _ = RefreshGameRemoteStatusAsync(game);
    }

    public void OpenExternalUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
    }

    private async Task<PortalCatalog> LoadCatalogAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            string json = await _http.GetStringAsync(RemoteCatalogUrl, cts.Token);
            var parsed = JsonSerializer.Deserialize<PortalCatalog>(json);
            if (parsed != null && parsed.Games.Count > 0) return parsed;
        }
        catch { }

        string fallbackPath = Path.Combine(AppContext.BaseDirectory, "wwwroot", "catalog.fallback.json");
        if (File.Exists(fallbackPath))
        {
            var local = JsonSerializer.Deserialize<PortalCatalog>(await File.ReadAllTextAsync(fallbackPath));
            if (local != null) return local;
        }

        return new PortalCatalog();
    }

    private async Task RefreshGameRemoteStatusAsync(GameCatalogEntry game)
    {
        var st = _states[game.Id];
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var remote = await FetchRemoteManifestAsync(game.ManifestUrl, cts.Token);
            if (remote == null)
            {
                st.StatusText = IsGameInstalledLocally(game)
                    ? $"Versão {st.InstalledVersion} instalada (modo offline)."
                    : "Aguardando publicação do primeiro build no GitHub Releases.";
                PushGameState(st);
                return;
            }

            _remoteManifests[game.Id] = remote;
            st.RemoteVersion = remote.Version;
            st.Changelog = remote.Changelog;
            st.ReleasedAt = remote.ReleasedAt;
            st.TotalGameBytes = remote.TotalBytes;

            string installDir = _config.GetGameInstallDir(game);
            var installed = DeltaPatchEngine.ReadInstalledManifest(installDir);
            bool hasExe = File.Exists(Path.Combine(installDir, !string.IsNullOrWhiteSpace(remote.Executable) ? remote.Executable : game.ExecutableRelativePath));

            long cachedResume = DeltaPatchEngine.EstimateCachedResumeBytes(installDir, remote);

            if (installed == null || !hasExe)
            {
                st.State = "not_installed";
                st.DeltaDownloadBytes = remote.TotalCompressedBytes;
                st.HasResumeData = cachedResume > 0;
                st.ResumedBytes = cachedResume;
                if (cachedResume > 0)
                {
                    st.DownloadedBytes = Math.Min(cachedResume, remote.TotalCompressedBytes);
                    st.ProgressPercent = remote.TotalCompressedBytes > 0 ? Math.Min(90.0, cachedResume * 90.0 / remote.TotalCompressedBytes) : 0;
                    long remaining = Math.Max(0, remote.TotalCompressedBytes - cachedResume);
                    st.StatusText = $"Download salvo ({FormatBytes(cachedResume)} concluídos · faltam {FormatBytes(remaining)}) — clique em Continuar.";
                }
                else
                {
                    st.StatusText = $"Versão {remote.Version} disponível ({FormatBytes(remote.TotalCompressedBytes)} download).";
                }
            }
            else if (string.Equals(installed.Version, remote.Version, StringComparison.OrdinalIgnoreCase) &&
                     installed.BuildNumber == remote.BuildNumber)
            {
                st.State = "ready";
                st.InstalledVersion = installed.Version;
                st.DeltaDownloadBytes = 0;
                st.ProgressPercent = 100;
                st.HasResumeData = false;
                st.ResumedBytes = 0;
                st.StatusText = $"Versão {installed.Version} atualizada — pronto para jogar!";
            }
            else
            {
                // Calcula estimativa rápida do delta comparando o manifesto instalado vs remoto
                var installedChunkSet = new HashSet<string>(
                    installed.Files.SelectMany(f => f.Chunks).Select(c => c.Sha256),
                    StringComparer.OrdinalIgnoreCase);
                long deltaEst = remote.Files
                    .SelectMany(f => f.Chunks)
                    .Where(c => c.Size > 0 && !installedChunkSet.Contains(c.Sha256))
                    .GroupBy(c => c.Sha256)
                    .Sum(g => (long)g.First().CompressedSize);

                st.State = "update_available";
                st.InstalledVersion = installed.Version;
                st.DeltaDownloadBytes = deltaEst;
                st.HasResumeData = cachedResume > 0;
                st.ResumedBytes = cachedResume;
                if (cachedResume > 0)
                {
                    st.DownloadedBytes = Math.Min(cachedResume, deltaEst);
                    long remaining = Math.Max(0, deltaEst - cachedResume);
                    st.StatusText = $"Atualização v{remote.Version} em andamento ({FormatBytes(cachedResume)} salvos · faltam {FormatBytes(remaining)}).";
                }
                else
                {
                    st.StatusText = $"Atualização v{remote.Version} disponível — apenas {FormatBytes(deltaEst)} para baixar (Delta)!";
                }
            }
        }
        catch (Exception ex)
        {
            st.StatusText = $"Sem conexão com GitHub Releases ({ex.Message}).";
        }
        PushGameState(st);
    }

    private async Task<DeltaManifest?> FetchRemoteManifestAsync(string url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        string busted = url.Contains('?') ? $"{url}&t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}" : $"{url}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        using var resp = await _http.GetAsync(busted, ct);
        if (!resp.IsSuccessStatusCode) return null;
        string json = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<DeltaManifest>(json);
    }

    public void CancelPortalUpdate()
    {
        _portalUpdateCts?.Cancel();
    }

    public async Task DownloadAndInstallPortalUpdateAsync()
    {
        if (!PortalUpdate.Available || string.IsNullOrWhiteSpace(PortalUpdate.DownloadUrl)) return;
        if (_portalUpdateCts != null) return;

        var cts = new CancellationTokenSource();
        _portalUpdateCts = cts;
        PortalUpdate.ErrorMessage = "";
        PortalUpdate.State = "downloading";
        PortalUpdate.ProgressPercent = 0;
        PortalUpdate.DownloadedBytes = 0;
        PortalUpdate.SpeedBytesPerSec = 0;
        PortalUpdate.EtaSeconds = -1;
        PortalUpdate.StatusText = "Conectando para baixar atualização do Portal...";
        PushPortalUpdate();

        string tempDir = Path.Combine(Path.GetTempPath(), "PlanetDiscoverPortal");
        Directory.CreateDirectory(tempDir);
        string setupPath = Path.Combine(tempDir, "PlanetDiscoverPortalSetup.exe");
        string partPath = setupPath + ".part";

        try
        {
            using var resp = await _http.GetAsync(PortalUpdate.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            resp.EnsureSuccessStatusCode();

            long total = resp.Content.Headers.ContentLength ?? PortalUpdate.TotalBytes;
            if (total > 0) PortalUpdate.TotalBytes = total;

            await using (var remoteStream = await resp.Content.ReadAsStreamAsync(cts.Token))
            await using (var fileStream = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
            {
                byte[] buffer = new byte[65536];
                long downloaded = 0;
                var sw = Stopwatch.StartNew();
                var lastPush = DateTime.UtcNow;

                int read;
                while ((read = await remoteStream.ReadAsync(buffer, 0, buffer.Length, cts.Token)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read), cts.Token);
                    downloaded += read;

                    var now = DateTime.UtcNow;
                    if ((now - lastPush).TotalMilliseconds >= 120 || (total > 0 && downloaded >= total))
                    {
                        lastPush = now;
                        double elapsedSec = Math.Max(0.1, sw.Elapsed.TotalSeconds);
                        double speed = downloaded / elapsedSec;
                        PortalUpdate.DownloadedBytes = downloaded;
                        PortalUpdate.SpeedBytesPerSec = speed;
                        if (total > 0)
                        {
                            PortalUpdate.ProgressPercent = Math.Min(99.0, downloaded * 100.0 / total);
                            PortalUpdate.EtaSeconds = speed > 1 ? Math.Max(0, (total - downloaded) / speed) : -1;
                            PortalUpdate.StatusText = $"Baixando Portal ({FormatBytes(downloaded)} / {FormatBytes(total)})...";
                        }
                        else
                        {
                            PortalUpdate.StatusText = $"Baixando Portal ({FormatBytes(downloaded)})...";
                        }
                        PushPortalUpdate();
                    }
                }
            }

            if (File.Exists(setupPath)) File.Delete(setupPath);
            File.Move(partPath, setupPath);

            PortalUpdate.State = "installing";
            PortalUpdate.ProgressPercent = 100;
            PortalUpdate.SpeedBytesPerSec = 0;
            PortalUpdate.EtaSeconds = 0;
            PortalUpdate.StatusText = "Instalando atualização do Portal e reiniciando...";
            PushPortalUpdate();

            Process.Start(new ProcessStartInfo
            {
                FileName = setupPath,
                Arguments = "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS /NORESTART /SP-",
                UseShellExecute = true
            });

            await Task.Delay(500);
            OnRequestAppShutdown?.Invoke();
        }
        catch (OperationCanceledException)
        {
            try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
            PortalUpdate.State = "available";
            PortalUpdate.ProgressPercent = 0;
            PortalUpdate.DownloadedBytes = 0;
            PortalUpdate.SpeedBytesPerSec = 0;
            PortalUpdate.EtaSeconds = -1;
            PortalUpdate.StatusText = "Atualização do Portal cancelada. Clique novamente para atualizar.";
            PushPortalUpdate();
        }
        catch (Exception ex)
        {
            try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
            PortalUpdate.State = "available";
            PortalUpdate.ProgressPercent = 0;
            PortalUpdate.SpeedBytesPerSec = 0;
            PortalUpdate.EtaSeconds = -1;
            PortalUpdate.ErrorMessage = $"Falha ao baixar atualização do Portal: {ex.Message}";
            PortalUpdate.StatusText = "Erro na atualização do Portal — clique para tentar novamente.";
            PushPortalUpdate();
        }
        finally
        {
            _portalUpdateCts = null;
            cts.Dispose();
        }
    }

    private void PushPortalUpdate()
    {
        OnEventToUi?.Invoke("portalUpdate", PortalUpdate);
    }

    private async Task CheckPortalSelfUpdateAsync()
    {
        try
        {
            string apiUrl = $"https://api.github.com/repos/{Catalog.PortalRepo}/releases/tags/{Catalog.PortalReleaseTag}";
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            using var resp = await _http.GetAsync(apiUrl, cts.Token);
            if (!resp.IsSuccessStatusCode) return;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(cts.Token));
            string name = doc.RootElement.TryGetProperty("name", out var nProp) ? (nProp.GetString() ?? "") : "";
            string fallbackUrl = $"https://github.com/{Catalog.PortalRepo}/releases/download/{Catalog.PortalReleaseTag}/PlanetDiscoverPortalSetup.exe";
            string downloadUrl = fallbackUrl;
            long setupSize = 0;

            if (doc.RootElement.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    string assetName = asset.TryGetProperty("name", out var an) ? (an.GetString() ?? "") : "";
                    if (assetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        if (asset.TryGetProperty("browser_download_url", out var urlProp) && !string.IsNullOrWhiteSpace(urlProp.GetString()))
                            downloadUrl = urlProp.GetString()!;
                        if (asset.TryGetProperty("size", out var sizeProp) && sizeProp.TryGetInt64(out long sz))
                            setupSize = sz;
                        break;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(name) && !name.Contains(LocalPortalVersion, StringComparison.OrdinalIgnoreCase))
            {
                RemotePortalUpdateVersion = name;
                RemotePortalUpdateUrl = downloadUrl;
                PortalUpdate.Available = true;
                if (PortalUpdate.State != "downloading" && PortalUpdate.State != "installing")
                    PortalUpdate.State = "available";
                PortalUpdate.LocalVersion = LocalPortalVersion;
                PortalUpdate.RemoteVersion = name;
                PortalUpdate.DownloadUrl = downloadUrl;
                PortalUpdate.TotalBytes = setupSize;
                PortalUpdate.StatusText = $"Nova versão do Portal disponível ({name}) — atualize o Portal primeiro.";
                PushFullSnapshot();
            }
            else
            {
                RemotePortalUpdateVersion = null;
                RemotePortalUpdateUrl = null;
                PortalUpdate.Available = false;
                PortalUpdate.State = "idle";
                PortalUpdate.DownloadUrl = "";
                PortalUpdate.RemoteVersion = "";
                PortalUpdate.TotalBytes = 0;
                PortalUpdate.StatusText = "";
                PushFullSnapshot();
            }
        }
        catch { }
    }

    private GameStateSnapshot BuildInitialState(GameCatalogEntry game)
    {
        string installDir = _config.GetGameInstallDir(game);
        if (!string.Equals(game.Status, "available", StringComparison.OrdinalIgnoreCase))
        {
            return new GameStateSnapshot
            {
                GameId = game.Id,
                State = "coming_soon",
                InstallDir = installDir,
                StatusText = "Em breve no Portal Planet Discover"
            };
        }

        var installed = DeltaPatchEngine.ReadInstalledManifest(installDir);
        bool hasExe = installed != null && File.Exists(Path.Combine(installDir, installed.Executable));
        return new GameStateSnapshot
        {
            GameId = game.Id,
            State = hasExe ? "ready" : "not_installed",
            InstalledVersion = installed?.Version ?? "",
            InstallDir = installDir,
            StatusText = hasExe ? $"Versão {installed!.Version} instalada." : "Verificando atualizações..."
        };
    }

    private bool IsGameInstalledLocally(GameCatalogEntry game)
    {
        string dir = _config.GetGameInstallDir(game);
        var installed = DeltaPatchEngine.ReadInstalledManifest(dir);
        return installed != null && File.Exists(Path.Combine(dir, installed.Executable));
    }

    private void PushFullSnapshot() => OnEventToUi?.Invoke("snapshot", GetFullSnapshotPayload());

    private void PushGameState(GameStateSnapshot st) => OnEventToUi?.Invoke("gameState", st);

    private void PushGameStateThrottled(GameStateSnapshot st)
    {
        var now = DateTime.UtcNow;
        if ((now - _lastProgressPushUtc).TotalMilliseconds < 100) return;
        _lastProgressPushUtc = now;
        OnEventToUi?.Invoke("gameState", st);
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
        if (bytes >= 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:0.0} KB";
        return $"{bytes} B";
    }
}
