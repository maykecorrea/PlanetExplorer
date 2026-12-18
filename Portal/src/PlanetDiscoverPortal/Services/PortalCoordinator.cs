using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

public sealed class PortalCoordinator
{
    private const string RemoteCatalogUrl = "https://raw.githubusercontent.com/maykecorrea/PlanetDiscover-Releases/main/catalog.json";

    private readonly HttpClient _http;
    private readonly PortalConfigStore _config;
    private readonly DeltaPatchEngine _patcher;
    private readonly PortalSelfUpdater _selfUpdater;
    private readonly Dictionary<string, DeltaManifest> _remoteManifests = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GameStateSnapshot> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CancellationTokenSource> _activeOps = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastProgressPushUtc = DateTime.MinValue;
    private PortalReleaseInfo? _remotePortalRelease;
    private CancellationTokenSource? _portalUpdateCts;
    private bool _portalUpdateInProgress;

    public PortalCatalog Catalog { get; private set; } = new();
    public PortalConfigStore ConfigStore => _config;
    public string LocalPortalVersion { get; }
    public string? RemotePortalUpdateUrl { get; private set; }
    public string? RemotePortalUpdateVersion { get; private set; }
    public PortalUpdateSnapshot PortalUpdate { get; private set; }

    public event Action<string, object>? OnEventToUi;
    public event Action? OnRequestAppShutdown;

    public PortalCoordinator()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PlanetDiscoverPortal/1.0");
        _config = new PortalConfigStore();
        _patcher = new DeltaPatchEngine(_http);
        _selfUpdater = new PortalSelfUpdater(_http);
        LocalPortalVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        PortalUpdate = new PortalUpdateSnapshot
        {
            State = "idle",
            LocalVersion = LocalPortalVersion
        };
    }

    public async Task InitializeAsync()
    {
        Catalog = await LoadCatalogAsync();
        foreach (var game in Catalog.Games)
        {
            _states[game.Id] = BuildInitialState(game);
        }

        PushFullSnapshot();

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
        _ = CheckPortalSelfUpdateAsync(allowAutoStart: false);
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

            void OnApplyProgress(double pct, long done, long total, double speed, double etaSec, string msg)
            {
                st.ProgressPercent = pct;
                st.DownloadedBytes = done;
                st.DeltaDownloadBytes = total;
                st.SpeedBytesPerSec = speed;
                st.EtaSeconds = etaSec;
                st.StatusText = msg;
                PushGameStateThrottled(st);
            }

            try
            {
                await _patcher.ApplyDeltaUpdateAsync(installDir, remote, plan, OnApplyProgress, cts.Token);
            }
            catch (LocalDataMismatchException)
            {
                // Algum arquivo local mudou fora do Portal: refaz a análise com verificação completa (só rebaixa o que for preciso)
                st.State = "verifying";
                st.StatusText = "Arquivo local alterado — verificando tudo e reparando...";
                PushGameState(st);
                var repairPlan = await _patcher.AnalyzeDeltaAsync(installDir, remote, true, analyzeProgress, cts.Token);
                st.State = "downloading";
                st.DeltaDownloadBytes = repairPlan.DownloadCompressedBytes;
                PushGameState(st);
                await _patcher.ApplyDeltaUpdateAsync(installDir, remote, repairPlan, OnApplyProgress, cts.Token);
            }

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
            st.StatusText = $"Sem conexão com GitHub Releases ({ex.Message}).";
        }
        PushGameState(st);
    }

    private async Task<DeltaManifest?> FetchRemoteManifestAsync(string url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        // 1) Manifesto v2 (blocos de conteúdo variável em packs) — atualizações rápidas
        if (url.EndsWith("/manifest.json", StringComparison.OrdinalIgnoreCase))
        {
            string v2Url = url.Substring(0, url.Length - "manifest.json".Length) + "manifest.v2.json";
            try
            {
                var v2 = await FetchManifestJsonAsync(v2Url, ct);
                if (v2 != null && v2.SchemaVersion >= 2 && v2.Files.Count > 0) return v2;
            }
            catch (OperationCanceledException) { throw; }
            catch { /* cai para o manifesto antigo */ }
        }

        // 2) Fallback: manifesto schema 1 (blocos fixos)
        return await FetchManifestJsonAsync(url, ct);
    }

    private async Task<DeltaManifest?> FetchManifestJsonAsync(string url, CancellationToken ct)
    {
        string busted = url.Contains('?') ? $"{url}&t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}" : $"{url}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        using var resp = await _http.GetAsync(busted, ct);
        if (!resp.IsSuccessStatusCode) return null;
        string json = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<DeltaManifest>(json);
    }

    private bool IsAnyGameBusy()
    {
        if (_activeOps.Count > 0) return true;
        foreach (var st in _states.Values)
        {
            if (st.State is "downloading" or "verifying" or "playing")
                return true;
        }
        return false;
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
