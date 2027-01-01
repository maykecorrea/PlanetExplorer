using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

public sealed class PortalCoordinator : IDisposable
{
    public const string DefaultRemoteCatalogUrl = "https://raw.githubusercontent.com/maykecorrea/PlanetDiscover-Releases/main/catalog.json";
    private const string DefaultReleasesRepo = "maykecorrea/PlanetDiscover-Releases";
    private static readonly Regex GameBuildTagRegex = new(@"^game-win64-v(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly TimeSpan FocusRecheckCooldown = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan BackgroundPollInterval = TimeSpan.FromMinutes(5);

    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly PortalConfigStore _config;
    private readonly DeltaPatchEngine _patcher;
    private readonly PortalSelfUpdater _selfUpdater;
    private readonly string _remoteCatalogUrl;
    private readonly string _gitHubApiBase;
    private readonly TimeSpan _retryBaseDelay;
    private readonly bool _enableBackgroundPoll;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly Dictionary<string, DeltaManifest> _remoteManifests = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GameStateSnapshot> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _activeOps = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _progressLock = new();
    private readonly CancellationTokenSource _disposeCts = new();
    private DateTime _lastProgressPushUtc = DateTime.MinValue;
    private DateTime _lastRemoteCheckUtc = DateTime.MinValue;
    private bool _initialized;
    private bool _backgroundPollStarted;
    private PortalReleaseInfo? _remotePortalRelease;
    private CancellationTokenSource? _portalUpdateCts;
    private bool _portalUpdateInProgress;

    private sealed class DirectProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;
        public DirectProgress(Action<T> handler) => _handler = handler;
        public void Report(T value) => _handler(value);
    }

    public PortalCatalog Catalog { get; private set; } = new();
    public PortalConfigStore ConfigStore => _config;
    public string LocalPortalVersion { get; }
    public string? RemotePortalUpdateUrl { get; private set; }
    public string? RemotePortalUpdateVersion { get; private set; }
    public PortalUpdateSnapshot PortalUpdate { get; private set; }

    public event Action<string, object>? OnEventToUi;
    public event Action? OnRequestAppShutdown;

    public PortalCoordinator()
        : this(http: null, configStore: null, remoteCatalogUrl: null, gitHubApiBaseUrl: null, retryBaseDelay: null, enableBackgroundPoll: true)
    {
    }

    public PortalCoordinator(
        HttpClient? http,
        PortalConfigStore? configStore = null,
        string? remoteCatalogUrl = null,
        string? gitHubApiBaseUrl = null,
        TimeSpan? retryBaseDelay = null,
        bool enableBackgroundPoll = false)
    {
        if (http != null)
        {
            _http = http;
            _ownsHttp = false;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(15)
            };
            _http = new HttpClient(handler, disposeHandler: true) { Timeout = TimeSpan.FromMinutes(15) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("PlanetDiscoverPortal/1.0");
            _ownsHttp = true;
        }

        _config = configStore ?? new PortalConfigStore();
        _remoteCatalogUrl = string.IsNullOrWhiteSpace(remoteCatalogUrl) ? DefaultRemoteCatalogUrl : remoteCatalogUrl.Trim();
        _gitHubApiBase = string.IsNullOrWhiteSpace(gitHubApiBaseUrl) ? "https://api.github.com" : gitHubApiBaseUrl.TrimEnd('/');
        _retryBaseDelay = retryBaseDelay ?? TimeSpan.FromMilliseconds(900);
        _enableBackgroundPoll = enableBackgroundPoll;

        _patcher = new DeltaPatchEngine(_http);
        _selfUpdater = new PortalSelfUpdater(_http, gitHubApiBaseUrl: _gitHubApiBase, retryBaseDelay: _retryBaseDelay);
        LocalPortalVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        PortalUpdate = new PortalUpdateSnapshot
        {
            State = "idle",
            LocalVersion = LocalPortalVersion
        };
    }

    public void Dispose()
    {
        try { _disposeCts.Cancel(); } catch { }
        foreach (var cts in _activeOps.Values)
        {
            try { cts.Cancel(); } catch { }
        }
        try { _portalUpdateCts?.Cancel(); } catch { }
        _disposeCts.Dispose();
        _initGate.Dispose();
        _refreshGate.Dispose();
        if (_ownsHttp) _http.Dispose();
    }

    public Task EnsureInitializedAsync() => InitializeAsync();

    public async Task InitializeAsync()
    {
        await _initGate.WaitAsync();
        try
        {
            if (_initialized)
            {
                PushFullSnapshot();
                return;
            }

            Catalog = await LoadCatalogAsync();
            foreach (var game in Catalog.Games)
            {
                _states[game.Id] = BuildInitialState(game);
            }

            _initialized = true;
            PushFullSnapshot();
        }
        finally
        {
            _initGate.Release();
        }

        // Em paralelo: checa auto-update do próprio Portal + manifesto delta de cada jogo disponível
        var tasks = new List<Task> { CheckPortalSelfUpdateAsync(allowAutoStart: true) };
        foreach (var game in Catalog.Games)
        {
            if (string.Equals(game.Status, "available", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(game.ManifestUrl))
            {
                tasks.Add(RefreshGameRemoteStatusAsync(game));
            }
        }
        await Task.WhenAll(tasks);
        _lastRemoteCheckUtc = DateTime.UtcNow;

        if (_enableBackgroundPoll && !_backgroundPollStarted)
        {
            _backgroundPollStarted = true;
            _ = RunBackgroundUpdatePollLoopAsync(_disposeCts.Token);
        }
    }

    private async Task RunBackgroundUpdatePollLoopAsync(CancellationToken ct)
    {
        try
        {
            using var timer = new PeriodicTimer(BackgroundPollInterval);
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (IsAnyGameBusy() || _portalUpdateInProgress) continue;
                await RefreshAllAsync(userInitiated: false);
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    public async Task OnWindowActivatedAsync()
    {
        if (!_initialized || IsAnyGameBusy() || _portalUpdateInProgress) return;
        if (DateTime.UtcNow - _lastRemoteCheckUtc < FocusRecheckCooldown) return;
        await RefreshAllAsync(userInitiated: false);
    }

    public object GetFullSnapshotPayload()
    {
        Dictionary<string, GameStateSnapshot> statesSnapshot;
        lock (_progressLock)
        {
            statesSnapshot = _states.ToDictionary(
                kv => kv.Key,
                kv => CloneGameState(kv.Value),
                StringComparer.OrdinalIgnoreCase);
        }

        return new
        {
            portalVersion = LocalPortalVersion,
            remotePortalUpdateVersion = RemotePortalUpdateVersion,
            remotePortalUpdateUrl = RemotePortalUpdateUrl,
            portalUpdate = PortalUpdate,
            catalog = Catalog,
            states = statesSnapshot
        };
    }

    public async Task RefreshAllAsync(bool userInitiated = true)
    {
        if (!await _refreshGate.WaitAsync(0))
            return;

        try
        {
            Catalog = await LoadCatalogAsync();
            var portalCheck = CheckPortalSelfUpdateAsync(allowAutoStart: false);

            var gameTasks = new List<Task>();
            foreach (var game in Catalog.Games)
            {
                if (!_states.ContainsKey(game.Id))
                    _states[game.Id] = BuildInitialState(game);

                var st = _states[game.Id];
                if (_activeOps.ContainsKey(game.Id) || st.State is "downloading" or "verifying" or "playing")
                    continue;

                if (string.Equals(game.Status, "available", StringComparison.OrdinalIgnoreCase))
                    gameTasks.Add(RefreshGameRemoteStatusAsync(game));
            }

            await Task.WhenAll(gameTasks.Append(portalCheck));
            _lastRemoteCheckUtc = DateTime.UtcNow;
            PushFullSnapshot();

            if (userInitiated)
            {
                var primary = Catalog.Games.FirstOrDefault(g => string.Equals(g.Status, "available", StringComparison.OrdinalIgnoreCase));
                if (primary != null && _states.TryGetValue(primary.Id, out var pst))
                {
                    string toastMsg = pst.State == "update_available"
                        ? $"Atualização v{pst.RemoteVersion} disponível ({FormatBytes(pst.DeltaDownloadBytes)})!"
                        : pst.UpdateCheckFailed
                            ? "Falha ao conectar ao GitHub Releases. Verifique sua conexão e tente novamente."
                            : !string.IsNullOrWhiteSpace(pst.InstalledVersion)
                                ? $"{primary.Title} v{pst.InstalledVersion} já está atualizado!"
                                : "Catálogo atualizado com sucesso.";
                    OnEventToUi?.Invoke("toast", new { text = toastMsg });
                }
            }
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    public async Task InstallOrUpdateGameAsync(string gameId, bool forceRepair = false)
    {
        var game = Catalog.Games.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game == null || !string.Equals(game.Status, "available", StringComparison.OrdinalIgnoreCase)) return;

        var cts = new CancellationTokenSource();
        if (!_activeOps.TryAdd(gameId, cts))
        {
            cts.Dispose();
            return;
        }

        var st = _states[gameId];
        st.ErrorMessage = "";
        st.IsCheckingUpdate = false;
        st.UpdateCheckFailed = false;

        try
        {
            st.State = "verifying";
            st.ProgressPercent = 0;
            st.StatusText = "Buscando manifesto de atualização no GitHub Releases...";
            PushGameState(st);

            var remote = await FetchRemoteManifestAsync(game.ManifestUrl, cts.Token).ConfigureAwait(false);
            if (remote == null)
                throw new InvalidOperationException("Manifesto de versão ainda não publicado no GitHub Releases (aguarde o próximo build finalizar).");

            _remoteManifests[gameId] = remote;
            st.RemoteVersion = remote.Version;
            st.Changelog = remote.Changelog;
            st.ReleasedAt = remote.ReleasedAt;
            st.TotalGameBytes = remote.TotalBytes;

            string installDir = _config.GetGameInstallDir(game);
            st.InstallDir = installDir;
            string exeRel = !string.IsNullOrWhiteSpace(remote.Executable) ? remote.Executable : game.ExecutableRelativePath;

            var analyzeProgress = new DirectProgress<(double pct, string msg)>(p =>
            {
                double clamped = Math.Clamp(p.pct, 0, 100);
                GameStateSnapshot? snapshot;
                lock (_progressLock)
                {
                    st.ProgressPercent = clamped;
                    st.StatusText = p.msg;
                    snapshot = CaptureSnapshotLocked(st, force: clamped >= 100);
                }
                if (snapshot != null)
                    OnEventToUi?.Invoke("gameState", snapshot);
            });

            void OnApplyProgress(double pct, long done, long total, double speed, double etaSec, string msg)
            {
                double clamped = Math.Clamp(pct, 0, 100);
                GameStateSnapshot? snapshot;
                lock (_progressLock)
                {
                    st.ProgressPercent = clamped;
                    st.DownloadedBytes = done;
                    st.DeltaDownloadBytes = total;
                    st.SpeedBytesPerSec = speed;
                    st.EtaSeconds = etaSec;
                    st.StatusText = msg;
                    snapshot = CaptureSnapshotLocked(st, force: clamped >= 100);
                }
                if (snapshot != null)
                    OnEventToUi?.Invoke("gameState", snapshot);
            }

            bool alreadyUpToDate = false;
            await Task.Run(async () =>
            {
                var plan = await _patcher.AnalyzeDeltaAsync(installDir, remote, forceRepair, analyzeProgress, cts.Token).ConfigureAwait(false);
                st.DeltaDownloadBytes = plan.DownloadCompressedBytes;

                if (plan.FilesNeedingUpdate.Count == 0 && plan.ObsoleteRelativePaths.Count == 0)
                {
                    st.State = "ready";
                    st.InstalledVersion = remote.Version;
                    st.ProgressPercent = 100;
                    st.IsCheckingUpdate = false;
                    st.UpdateCheckFailed = false;
                    st.StatusText = $"Todos os {plan.FilesUpToDate} arquivos verificados — pronto para jogar!";
                    PushGameState(st);
                    alreadyUpToDate = true;
                    return;
                }

                if (IsGameExecutableRunning(installDir, exeRel))
                    throw new InvalidOperationException("O jogo ainda está aberto em segundo plano. Feche o jogo (ou encerre PlanetDiscover.exe no Gerenciador de Tarefas) e clique em Continuar.");

                st.State = "downloading";
                st.ProgressPercent = 0;
                st.StatusText = plan.ChunksReusedLocally > 0
                    ? $"Atualização Delta: reaproveitando {plan.ChunksReusedLocally} blocos locais, baixando {FormatBytes(plan.DownloadCompressedBytes)}..."
                    : $"Baixando instalação inicial ({FormatBytes(plan.DownloadCompressedBytes)})...";
                PushGameState(st);

                try
                {
                    await _patcher.ApplyDeltaUpdateAsync(installDir, remote, plan, OnApplyProgress, cts.Token).ConfigureAwait(false);
                }
                catch (LocalDataMismatchException ex)
                {
                    // Algum bloco local/staged divergiu: descarta apenas os chunks staged do arquivo afetado e refaz análise/reparo.
                    var badFile = remote.Files.FirstOrDefault(f => string.Equals(f.Path, ex.RelativePath, StringComparison.OrdinalIgnoreCase));
                    DeltaPatchEngine.PurgeStagedChunksForFile(installDir, badFile);

                    st.State = "verifying";
                    st.ProgressPercent = 0;
                    st.StatusText = $"Arquivo inconsistente ({Path.GetFileName(ex.RelativePath)}) — validando e reparando...";
                    PushGameState(st);

                    var repairPlan = await _patcher.AnalyzeDeltaAsync(installDir, remote, true, analyzeProgress, cts.Token).ConfigureAwait(false);

                    if ((repairPlan.FilesNeedingUpdate.Count > 0 || repairPlan.ObsoleteRelativePaths.Count > 0) &&
                        IsGameExecutableRunning(installDir, exeRel))
                    {
                        throw new InvalidOperationException("O jogo ainda está aberto em segundo plano. Feche o jogo (ou encerre PlanetDiscover.exe no Gerenciador de Tarefas) e clique em Continuar.");
                    }

                    st.State = "downloading";
                    st.ProgressPercent = 0;
                    st.DeltaDownloadBytes = repairPlan.DownloadCompressedBytes;
                    PushGameState(st);
                    await _patcher.ApplyDeltaUpdateAsync(installDir, remote, repairPlan, OnApplyProgress, cts.Token).ConfigureAwait(false);
                }
            }, cts.Token).ConfigureAwait(false);

            if (alreadyUpToDate)
                return;

            st.State = "ready";
            st.InstalledVersion = remote.Version;
            st.ProgressPercent = 100;
            st.SpeedBytesPerSec = 0;
            st.EtaSeconds = 0;
            st.HasResumeData = false;
            st.ResumedBytes = 0;
            st.IsCheckingUpdate = false;
            st.UpdateCheckFailed = false;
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
            _activeOps.TryRemove(gameId, out _);
            cts.Dispose();
        }
    }

    public void CancelOperation(string gameId)
    {
        if (_activeOps.TryGetValue(gameId, out var cts))
        {
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
        }
    }

    public void LaunchGame(string gameId)
    {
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
                st.IsCheckingUpdate = false;
                st.StatusText = $"{game.Title} em execução...";
                PushGameState(st);

                _ = Task.Run(async () =>
                {
                    try { await proc.WaitForExitAsync(); } catch { }
                    st.State = "ready";
                    st.IsCheckingUpdate = true;
                    st.UpdateCheckFailed = false;
                    st.StatusText = "Verificando atualizações...";
                    PushGameState(st);

                    await RefreshGameRemoteStatusAsync(game);
                    _lastRemoteCheckUtc = DateTime.UtcNow;
                    _ = CheckPortalSelfUpdateAsync(allowAutoStart: false);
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
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                string busted = AppendCacheBuster(_remoteCatalogUrl, attempt);
                string json = await _http.GetStringAsync(busted, cts.Token);
                var parsed = JsonSerializer.Deserialize<PortalCatalog>(json);
                if (parsed != null && parsed.Games.Count > 0) return parsed;
            }
            catch { }

            if (attempt < 2 && _retryBaseDelay > TimeSpan.Zero)
            {
                try { await Task.Delay(_retryBaseDelay, _disposeCts.Token); } catch { break; }
            }
        }

        string fallbackPath = Path.Combine(AppContext.BaseDirectory, "wwwroot", "catalog.fallback.json");
        if (File.Exists(fallbackPath))
        {
            try
            {
                var local = JsonSerializer.Deserialize<PortalCatalog>(await File.ReadAllTextAsync(fallbackPath));
                if (local != null && local.Games.Count > 0) return local;
            }
            catch { }
        }

        return new PortalCatalog();
    }

    private async Task RefreshGameRemoteStatusAsync(GameCatalogEntry game)
    {
        var st = _states[game.Id];
        st.IsCheckingUpdate = true;
        st.UpdateCheckFailed = false;
        PushGameState(st);

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var remote = await FetchRemoteManifestAsync(game.ManifestUrl, cts.Token);
            if (remote == null)
            {
                st.IsCheckingUpdate = false;
                st.UpdateCheckFailed = true;
                st.StatusText = IsGameInstalledLocally(game)
                    ? "Sem conexão para verificar atualizações — clique em ↻ para tentar novamente."
                    : "Aguardando conexão com GitHub Releases — clique em ↻ para tentar novamente.";
                PushGameState(st);
                return;
            }

            _remoteManifests[game.Id] = remote;
            st.RemoteVersion = remote.Version;
            st.Changelog = remote.Changelog;
            st.ReleasedAt = remote.ReleasedAt;
            st.TotalGameBytes = remote.TotalBytes;
            st.IsCheckingUpdate = false;
            st.UpdateCheckFailed = false;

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

                // Instalação feita pelo launcher antigo (blocos fixos): os hashes não são comparáveis com os blocos novos.
                // O tamanho real só é conhecido após varrer os arquivos locais (acontece ao clicar em atualizar).
                bool migrating = installed.Chunking == null && remote.Chunking != null;
                st.State = "update_available";
                st.InstalledVersion = installed.Version;
                st.DeltaDownloadBytes = migrating ? 0 : deltaEst;
                st.HasResumeData = cachedResume > 0;
                st.ResumedBytes = cachedResume;
                if (cachedResume > 0)
                {
                    st.DownloadedBytes = Math.Min(cachedResume, deltaEst);
                    long remaining = Math.Max(0, deltaEst - cachedResume);
                    st.StatusText = $"Atualização v{remote.Version} em andamento ({FormatBytes(cachedResume)} salvos · faltam {FormatBytes(remaining)}).";
                }
                else if (migrating)
                {
                    st.StatusText = $"Atualização v{remote.Version} disponível — o Portal vai comparar seus arquivos e baixar só o que mudou (Delta).";
                }
                else
                {
                    st.StatusText = $"Atualização v{remote.Version} disponível — apenas {FormatBytes(deltaEst)} para baixar (Delta)!";
                }
            }
        }
        catch (Exception ex)
        {
            st.IsCheckingUpdate = false;
            st.UpdateCheckFailed = true;
            st.StatusText = $"Sem conexão com GitHub Releases ({ex.Message}) — clique em ↻.";
        }
        PushGameState(st);
    }

    public async Task<DeltaManifest?> FetchRemoteManifestAsync(string url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        // 1) Manifesto v2 (blocos de conteúdo variável em packs) com retry automático em falhas transitórias
        string primaryV2Url = url.EndsWith("/manifest.json", StringComparison.OrdinalIgnoreCase)
            ? url.Substring(0, url.Length - "manifest.json".Length) + "manifest.v2.json"
            : url;

        var v2 = await FetchManifestJsonWithRetryAsync(primaryV2Url, ct).ConfigureAwait(false);
        if (v2 != null && v2.Files.Count > 0) return v2;

        // 2) Auto-cura via GitHub Releases API: se game-win64-latest estiver degradado ou com erro CDN,
        //    descobre a release imutável game-win64-v* mais recente com manifest.v2.json válido.
        var healed = await TryFetchLatestManifestViaReleasesApiAsync(ct).ConfigureAwait(false);
        if (healed != null && healed.Files.Count > 0) return healed;

        // 3) Fallback legado: manifesto schema 1 (somente se a URL original era /manifest.json)
        if (!string.Equals(primaryV2Url, url, StringComparison.OrdinalIgnoreCase))
        {
            var v1 = await FetchManifestJsonWithRetryAsync(url, ct).ConfigureAwait(false);
            if (v1 != null && v1.Files.Count > 0) return v1;
        }

        return null;
    }

    private async Task<DeltaManifest?> FetchManifestJsonWithRetryAsync(string url, CancellationToken ct)
    {
        const int maxAttempts = 3;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                string busted = AppendCacheBuster(url, attempt);
                using var resp = await _http.GetAsync(busted, ct).ConfigureAwait(false);

                if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                    return null;

                if (!resp.IsSuccessStatusCode)
                {
                    if (IsTransientStatus(resp.StatusCode) && attempt < maxAttempts)
                    {
                        await DelayRetryAsync(attempt, ct).ConfigureAwait(false);
                        continue;
                    }
                    return null;
                }

                string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var parsed = JsonSerializer.Deserialize<DeltaManifest>(json);
                if (parsed != null && parsed.Files.Count > 0) return parsed;
                return null;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch when (attempt < maxAttempts)
            {
                await DelayRetryAsync(attempt, ct).ConfigureAwait(false);
            }
            catch
            {
                return null;
            }
        }
        return null;
    }

    private async Task<DeltaManifest?> TryFetchLatestManifestViaReleasesApiAsync(CancellationToken ct)
    {
        try
        {
            string repo = string.IsNullOrWhiteSpace(Catalog.PortalRepo) ? DefaultReleasesRepo : Catalog.PortalRepo.Trim();
            string apiUrl = $"{_gitHubApiBase}/repos/{repo}/releases?per_page=15";
            using var resp = await _http.GetAsync(apiUrl, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

            var candidates = new List<(int Build, string ManifestUrl)>();
            string? latestTagManifestUrl = null;

            foreach (var rel in doc.RootElement.EnumerateArray())
            {
                if (rel.TryGetProperty("draft", out var dProp) && dProp.ValueKind == JsonValueKind.True)
                    continue;

                string tagName = rel.TryGetProperty("tag_name", out var tProp) ? (tProp.GetString() ?? "") : "";
                if (string.IsNullOrWhiteSpace(tagName)) continue;

                string? assetUrl = null;
                if (rel.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.TryGetProperty("name", out var an) ? (an.GetString() ?? "") : "";
                        if (string.Equals(name, "manifest.v2.json", StringComparison.OrdinalIgnoreCase))
                        {
                            assetUrl = asset.TryGetProperty("browser_download_url", out var au) ? au.GetString() : null;
                            break;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(assetUrl)) continue;

                var m = GameBuildTagRegex.Match(tagName);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int buildNum))
                {
                    candidates.Add((buildNum, assetUrl));
                }
                else if (string.Equals(tagName, "game-win64-latest", StringComparison.OrdinalIgnoreCase))
                {
                    latestTagManifestUrl = assetUrl;
                }
            }

            foreach (var cand in candidates.OrderByDescending(c => c.Build).Take(3))
            {
                var manifest = await FetchManifestJsonWithRetryAsync(cand.ManifestUrl, ct).ConfigureAwait(false);
                if (manifest != null && manifest.Files.Count > 0)
                    return manifest;
            }

            if (!string.IsNullOrWhiteSpace(latestTagManifestUrl))
            {
                var manifest = await FetchManifestJsonWithRetryAsync(latestTagManifestUrl, ct).ConfigureAwait(false);
                if (manifest != null && manifest.Files.Count > 0)
                    return manifest;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch { }

        return null;
    }

    private async Task DelayRetryAsync(int attempt, CancellationToken ct)
    {
        if (_retryBaseDelay <= TimeSpan.Zero) return;
        await Task.Delay(TimeSpan.FromMilliseconds(_retryBaseDelay.TotalMilliseconds * attempt), ct).ConfigureAwait(false);
    }

    private static string AppendCacheBuster(string url, int attempt = 1)
    {
        long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string sep = url.Contains('?') ? "&" : "?";
        return $"{url}{sep}t={ts}_{attempt}";
    }

    private static bool IsTransientStatus(HttpStatusCode code)
        => code is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout
            or HttpStatusCode.InternalServerError;

    private bool IsAnyGameBusy()
    {
        if (!_activeOps.IsEmpty) return true;
        foreach (var st in _states.Values)
        {
            if (st.State is "downloading" or "verifying" or "playing")
                return true;
        }
        return false;
    }

    private static bool IsGameExecutableRunning(string installDir, string exeRel)
    {
        if (string.IsNullOrWhiteSpace(installDir) || string.IsNullOrWhiteSpace(exeRel))
            return false;
        if (!Directory.Exists(installDir))
            return false;

        string normalizedExeRel = exeRel.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        string procName = Path.GetFileNameWithoutExtension(normalizedExeRel);
        if (string.IsNullOrWhiteSpace(procName))
            return false;

        string fullInstallDir;
        string fullExePath;
        try
        {
            fullInstallDir = Path.GetFullPath(installDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            fullExePath = Path.GetFullPath(Path.Combine(installDir, normalizedExeRel));
        }
        catch
        {
            return false;
        }

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        Process[] procs;
        try
        {
            procs = Process.GetProcessesByName(procName);
        }
        catch
        {
            return false;
        }

        bool running = false;
        foreach (var proc in procs)
        {
            try
            {
                if (!running && !proc.HasExited)
                {
                    string? mainPath = null;
                    try
                    {
                        mainPath = proc.MainModule?.FileName;
                    }
                    catch (Win32Exception)
                    {
                        // Sem permissão para inspecionar o módulo (ex.: outro usuário/elevado): evita falso positivo.
                        continue;
                    }
                    catch (InvalidOperationException)
                    {
                        // Processo encerrou entre a listagem e a leitura do módulo.
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(mainPath))
                    {
                        string fullMainPath = Path.GetFullPath(mainPath);
                        if (string.Equals(fullMainPath, fullExePath, comparison) ||
                            fullMainPath.StartsWith(fullInstallDir, comparison))
                        {
                            running = true;
                        }
                    }
                }
            }
            catch
            {
                // Cross-platform/permissões: ignora sem falhar.
            }
            finally
            {
                proc.Dispose();
            }
        }

        return running;
    }

    private void PushPortalUpdate(PortalUpdateSnapshot snap)
    {
        PortalUpdate = snap;
        OnEventToUi?.Invoke("portalUpdate", snap);
    }

    private async Task CheckPortalSelfUpdateAsync(bool allowAutoStart)
    {
        if (_portalUpdateInProgress) return;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var release = await _selfUpdater.CheckForUpdateAsync(Catalog, LocalPortalVersion, cts.Token);
            if (release == null)
            {
                if (_remotePortalRelease != null || PortalUpdate.State is "error" or "available")
                {
                    _remotePortalRelease = null;
                    RemotePortalUpdateVersion = null;
                    RemotePortalUpdateUrl = null;
                    PushPortalUpdate(new PortalUpdateSnapshot
                    {
                        State = "idle",
                        LocalVersion = LocalPortalVersion
                    });
                    PushFullSnapshot();
                }
                return;
            }

            string preferredUrl = !string.IsNullOrWhiteSpace(release.SetupUrl)
                ? release.SetupUrl
                : release.PortableUrl;

            _remotePortalRelease = release;
            RemotePortalUpdateVersion = release.Version;
            RemotePortalUpdateUrl = preferredUrl;

            PushPortalUpdate(new PortalUpdateSnapshot
            {
                State = "available",
                LocalVersion = LocalPortalVersion,
                RemoteVersion = release.Version,
                DownloadUrl = preferredUrl,
                TotalBytes = release.SetupSize > 0 ? release.SetupSize : release.PortableSize,
                StatusText = $"Nova versão do Portal v{release.Version} disponível."
            });
            PushFullSnapshot();

            if (allowAutoStart && PortalSelfUpdater.ShouldAutoUpgradeOnLaunch() && !IsAnyGameBusy())
            {
                await StartPortalSelfUpdateAsync();
            }
        }
        catch { }
    }

    public async Task StartPortalSelfUpdateAsync()
    {
        if (_portalUpdateInProgress) return;

        bool needsFreshCheck = _remotePortalRelease == null
            || string.Equals(PortalUpdate.State, "error", StringComparison.OrdinalIgnoreCase);

        if (needsFreshCheck)
        {
            PushPortalUpdate(new PortalUpdateSnapshot
            {
                State = "checking",
                LocalVersion = LocalPortalVersion,
                RemoteVersion = RemotePortalUpdateVersion ?? "",
                DownloadUrl = RemotePortalUpdateUrl ?? "",
                StatusText = "Verificando servidores de atualização do Portal..."
            });

            using var checkCts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            _remotePortalRelease = await _selfUpdater.CheckForUpdateAsync(Catalog, LocalPortalVersion, checkCts.Token);
            if (_remotePortalRelease == null)
            {
                RemotePortalUpdateVersion = null;
                RemotePortalUpdateUrl = null;
                PushPortalUpdate(new PortalUpdateSnapshot
                {
                    State = "idle",
                    LocalVersion = LocalPortalVersion,
                    StatusText = "Nenhuma atualização válida disponível no momento."
                });
                PushFullSnapshot();
                return;
            }

            RemotePortalUpdateVersion = _remotePortalRelease.Version;
            RemotePortalUpdateUrl = !string.IsNullOrWhiteSpace(_remotePortalRelease.SetupUrl)
                ? _remotePortalRelease.SetupUrl
                : _remotePortalRelease.PortableUrl;
        }

        if (IsAnyGameBusy())
        {
            PushPortalUpdate(new PortalUpdateSnapshot
            {
                State = "error",
                LocalVersion = LocalPortalVersion,
                RemoteVersion = _remotePortalRelease!.Version,
                DownloadUrl = RemotePortalUpdateUrl ?? _remotePortalRelease.SetupUrl,
                StatusText = "Finalize o download ou feche o jogo antes de reiniciar o Portal.",
                ErrorMessage = "Há um jogo em execução ou download ativo."
            });
            return;
        }

        _portalUpdateInProgress = true;
        _portalUpdateCts?.Cancel();
        _portalUpdateCts = new CancellationTokenSource();

        try
        {
            await _selfUpdater.DownloadAndInstallAsync(
                _remotePortalRelease!,
                LocalPortalVersion,
                PushPortalUpdate,
                () => OnRequestAppShutdown?.Invoke(),
                _portalUpdateCts.Token);
        }
        finally
        {
            _portalUpdateInProgress = false;
            _portalUpdateCts?.Dispose();
            _portalUpdateCts = null;
        }
    }

    public void CancelPortalSelfUpdate()
    {
        _portalUpdateCts?.Cancel();
    }

    public void DismissPortalUpdateError()
    {
        if (_portalUpdateInProgress) return;
        if (!string.Equals(PortalUpdate.State, "error", StringComparison.OrdinalIgnoreCase)) return;

        PushPortalUpdate(new PortalUpdateSnapshot
        {
            State = "idle",
            LocalVersion = LocalPortalVersion,
            RemoteVersion = "",
            DownloadUrl = "",
            StatusText = "",
            ErrorMessage = ""
        });
        PushFullSnapshot();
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
            IsCheckingUpdate = !string.IsNullOrWhiteSpace(game.ManifestUrl),
            UpdateCheckFailed = false,
            StatusText = "Verificando atualizações..."
        };
    }

    private bool IsGameInstalledLocally(GameCatalogEntry game)
    {
        string dir = _config.GetGameInstallDir(game);
        var installed = DeltaPatchEngine.ReadInstalledManifest(dir);
        return installed != null && File.Exists(Path.Combine(dir, installed.Executable));
    }

    private void PushFullSnapshot() => OnEventToUi?.Invoke("snapshot", GetFullSnapshotPayload());

    private void PushGameState(GameStateSnapshot st)
    {
        GameStateSnapshot snapshot;
        lock (_progressLock)
        {
            snapshot = CaptureSnapshotLocked(st, force: true)!;
        }
        OnEventToUi?.Invoke("gameState", snapshot);
    }

    private void PushGameStateThrottled(GameStateSnapshot st)
    {
        GameStateSnapshot? snapshot;
        lock (_progressLock)
        {
            snapshot = CaptureSnapshotLocked(st, force: false);
        }
        if (snapshot != null)
            OnEventToUi?.Invoke("gameState", snapshot);
    }

    private GameStateSnapshot? CaptureSnapshotLocked(GameStateSnapshot st, bool force)
    {
        var now = DateTime.UtcNow;
        if (!force && (now - _lastProgressPushUtc).TotalMilliseconds < 100)
            return null;
        _lastProgressPushUtc = now;
        return CloneGameState(st);
    }

    private static GameStateSnapshot CloneGameState(GameStateSnapshot s) => new()
    {
        GameId = s.GameId,
        State = s.State,
        InstalledVersion = s.InstalledVersion,
        RemoteVersion = s.RemoteVersion,
        Changelog = s.Changelog,
        ReleasedAt = s.ReleasedAt,
        InstallDir = s.InstallDir,
        TotalGameBytes = s.TotalGameBytes,
        DeltaDownloadBytes = s.DeltaDownloadBytes,
        ProgressPercent = s.ProgressPercent,
        DownloadedBytes = s.DownloadedBytes,
        SpeedBytesPerSec = s.SpeedBytesPerSec,
        EtaSeconds = s.EtaSeconds,
        HasResumeData = s.HasResumeData,
        ResumedBytes = s.ResumedBytes,
        StatusText = s.StatusText,
        ErrorMessage = s.ErrorMessage,
        IsCheckingUpdate = s.IsCheckingUpdate,
        UpdateCheckFailed = s.UpdateCheckFailed
    };

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
        if (bytes >= 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:0.0} KB";
        return $"{bytes} B";
    }
}
