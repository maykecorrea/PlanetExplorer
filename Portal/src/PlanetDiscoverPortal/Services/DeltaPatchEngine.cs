using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

/// <summary>
/// Motor de atualização diferencial (Delta Patcher) por blocos SHA-256.
/// - Compara arquivo por arquivo e chunk por chunk (8 MB) contra o build instalado no PC.
/// - Baixa SOMENTE os chunks novos ou modificados em paralelo (até 6 conexões simultâneas).
/// - Valida SHA-256 de cada chunk baixado, remonta atomicamente (.tmp -> destino) e remove arquivos obsoletos.
/// </summary>
public sealed class DeltaPatchEngine
{
    public const string InstalledManifestFileName = ".portal_installed_manifest.json";
    public const string StagingDirName = ".portal_staging_chunks";
    private const int MaxConcurrentDownloads = 6;
    private const int MaxRetriesPerChunk = 4;

    private readonly HttpClient _http;

    public DeltaPatchEngine(HttpClient http)
    {
        _http = http;
    }

    /// <summary>
    /// Estima rapidamente quantos bytes comprimidos já estão salvos em disco (.bin validados ou .gz.part em andamento)
    /// para exibir o botão "CONTINUAR" e o progresso salvo ao reabrir/pausar o Portal.
    /// </summary>
    public static long EstimateCachedResumeBytes(string installDir, DeltaManifest? remote)
    {
        if (remote == null || string.IsNullOrWhiteSpace(installDir)) return 0;
        string stagingDir = Path.Combine(installDir, StagingDirName);
        if (!Directory.Exists(stagingDir)) return 0;

        long saved = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in remote.Files)
        {
            foreach (var ch in file.Chunks)
            {
                if (ch.Size <= 0 || string.IsNullOrWhiteSpace(ch.Sha256) || !seen.Add(ch.Sha256)) continue;
                try
                {
                    string binPath = Path.Combine(stagingDir, $"{ch.Sha256}.bin");
                    if (File.Exists(binPath) && new FileInfo(binPath).Length == ch.Size)
                    {
                        saved += ch.CompressedSize;
                        continue;
                    }

                    string partPath = Path.Combine(stagingDir, $"{ch.Sha256}.gz.part");
                    if (File.Exists(partPath))
                    {
                        long partLen = new FileInfo(partPath).Length;
                        if (partLen > 0)
                            saved += Math.Min(partLen, ch.CompressedSize);
                    }
                }
                catch { }
            }
        }
        return saved;
    }

    public static DeltaManifest? ReadInstalledManifest(string installDir)
    {
        try
        {
            string path = Path.Combine(installDir, InstalledManifestFileName);
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<DeltaManifest>(File.ReadAllText(path));
        }
        catch
        {
            return null;
        }
    }

    public async Task<DeltaPlan> AnalyzeDeltaAsync(
        string installDir,
        DeltaManifest remote,
        bool forceFullHashCheck,
        IProgress<(double percent, string status)>? progress,
        CancellationToken ct)
    {
        var plan = new DeltaPlan { TotalGameBytes = remote.TotalBytes };
        var installed = ReadInstalledManifest(installDir);
        var remotePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < remote.Files.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var rf = remote.Files[i];
            remotePaths.Add(rf.Path);

            if (i % 12 == 0)
            {
                double pct = remote.Files.Count > 0 ? (i * 100.0 / remote.Files.Count) : 100.0;
                progress?.Report((pct, $"Verificando arquivos ({i + 1}/{remote.Files.Count})..."));
            }

            string localPath = ResolveSafePath(installDir, rf.Path);
            if (!File.Exists(localPath))
            {
                AddFileFullyToPlan(plan, rf);
                continue;
            }

            var info = new FileInfo(localPath);
            if (!forceFullHashCheck && installed != null)
            {
                var prevFile = installed.Files.FirstOrDefault(f => string.Equals(f.Path, rf.Path, StringComparison.OrdinalIgnoreCase));
                if (prevFile != null &&
                    string.Equals(prevFile.Sha256, rf.Sha256, StringComparison.OrdinalIgnoreCase) &&
                    info.Length == rf.Size)
                {
                    plan.FilesUpToDate++;
                    plan.ChunksReusedLocally += rf.Chunks.Count;
                    continue;
                }
            }

            // Verifica SHA-256 do arquivo local completo ou chunk a chunk para reaproveitar blocos intactos
            if (info.Length == rf.Size && rf.Chunks.Count <= 1)
            {
                string localSha = await ComputeFileSha256Async(localPath, ct);
                if (string.Equals(localSha, rf.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    plan.FilesUpToDate++;
                    plan.ChunksReusedLocally += rf.Chunks.Count;
                    continue;
                }
                AddFileFullyToPlan(plan, rf);
            }
            else
            {
                var intactChunks = await FindIntactLocalChunksAsync(localPath, rf, ct);
                if (intactChunks.Count == rf.Chunks.Count && info.Length == rf.Size)
                {
                    plan.FilesUpToDate++;
                    plan.ChunksReusedLocally += rf.Chunks.Count;
                }
                else
                {
                    plan.FilesToPatch++;
                    plan.FilesNeedingUpdate.Add(rf);
                    plan.IntactLocalChunkIndicesByFile[rf.Path] = intactChunks;
                    plan.ChunksReusedLocally += intactChunks.Count;
                    foreach (var ch in rf.Chunks)
                    {
                        if (!intactChunks.Contains(ch.Index) && ch.Size > 0)
                        {
                            plan.ChunksToDownload++;
                            plan.DownloadCompressedBytes += ch.CompressedSize;
                        }
                    }
                }
            }
        }

        // Identifica arquivos obsoletos da versão instalada anterior para limpeza
        if (installed != null)
        {
            foreach (var oldFile in installed.Files)
            {
                if (!remotePaths.Contains(oldFile.Path))
                    plan.ObsoleteRelativePaths.Add(oldFile.Path);
            }
        }

        return plan;
    }

    public async Task ApplyDeltaUpdateAsync(
        string installDir,
        DeltaManifest remote,
        DeltaPlan plan,
        Action<double, long, long, double, double, string> onProgress,
        CancellationToken ct)
    {
        Directory.CreateDirectory(installDir);
        string stagingDir = Path.Combine(installDir, StagingDirName);
        Directory.CreateDirectory(stagingDir);

        // 1) Lista deduplicada de chunks únicos a baixar (por SHA-256)
        var uniqueChunksToDownload = new Dictionary<string, ManifestChunk>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in plan.FilesNeedingUpdate)
        {
            plan.IntactLocalChunkIndicesByFile.TryGetValue(file.Path, out var intact);
            foreach (var ch in file.Chunks)
            {
                if (ch.Size <= 0 || string.IsNullOrWhiteSpace(ch.Url)) continue;
                if (intact != null && intact.Contains(ch.Index)) continue;
                uniqueChunksToDownload.TryAdd(ch.Sha256, ch);
            }
        }

        long totalDownloadBytes = uniqueChunksToDownload.Values.Sum(c => (long)c.CompressedSize);
        long downloadedBytes = 0; // total concluído (cache reaproveitado + baixado nesta sessão)
        var speedTracker = new RollingSpeedTracker();

        // 2) Download paralelo com retomada (HTTP Range + cache .bin/.gz.part) e validação SHA-256
        using var sem = new SemaphoreSlim(MaxConcurrentDownloads);
        var tasks = uniqueChunksToDownload.Values.Select(async chunk =>
        {
            await sem.WaitAsync(ct);
            try
            {
                string chunkOut = Path.Combine(stagingDir, $"{chunk.Sha256}.bin");
                if (File.Exists(chunkOut) && new FileInfo(chunkOut).Length == chunk.Size)
                {
                    string existingSha = await ComputeFileSha256Async(chunkOut, ct);
                    if (string.Equals(existingSha, chunk.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        long done = Interlocked.Add(ref downloadedBytes, chunk.CompressedSize);
                        ReportDownloadProgress(done, totalDownloadBytes, speedTracker, $"Retomando (já salvo): {chunk.AssetName}...", onProgress);
                        return;
                    }
                    try { File.Delete(chunkOut); } catch { }
                }

                string partPath = Path.Combine(stagingDir, $"{chunk.Sha256}.gz.part");
                await DownloadAndVerifyChunkResumableAsync(
                    chunk,
                    partPath,
                    chunkOut,
                    cachedBytes =>
                    {
                        long done = Interlocked.Add(ref downloadedBytes, cachedBytes);
                        ReportDownloadProgress(done, totalDownloadBytes, speedTracker, $"Retomando {chunk.AssetName}...", onProgress);
                    },
                    networkBytesDelta =>
                    {
                        long done = Interlocked.Add(ref downloadedBytes, networkBytesDelta);
                        if (networkBytesDelta > 0) speedTracker.AddNetworkBytes(networkBytesDelta);
                        ReportDownloadProgress(done, totalDownloadBytes, speedTracker, $"Baixando {chunk.AssetName}...", onProgress);
                    },
                    ct);
            }
            finally
            {
                sem.Release();
            }
        }).ToArray();

        await Task.WhenAll(tasks);

        // 3) Remontagem atômica dos arquivos alterados (reaproveitando chunks locais intactos + chunks novos)
        int totalToAssemble = plan.FilesNeedingUpdate.Count;
        for (int i = 0; i < totalToAssemble; i++)
        {
            ct.ThrowIfCancellationRequested();
            var rf = plan.FilesNeedingUpdate[i];
            double assemblePct = 90.0 + (totalToAssemble > 0 ? (i * 9.0 / totalToAssemble) : 9.0);
            onProgress(assemblePct, totalDownloadBytes, totalDownloadBytes, 0, -1, $"Aplicando patch: {rf.Path}");

            await AssembleFileAtomicallyAsync(installDir, stagingDir, rf, plan, ct);
        }

        // 4) Remove arquivos obsoletos da versão antiga
        foreach (string rel in plan.ObsoleteRelativePaths)
        {
            string obsoletePath = ResolveSafePath(installDir, rel);
            if (File.Exists(obsoletePath))
            {
                try { File.Delete(obsoletePath); } catch { }
            }
        }

        // 5) Grava o manifesto instalado atualizado
        string installedManifestPath = Path.Combine(installDir, InstalledManifestFileName);
        await File.WriteAllTextAsync(
            installedManifestPath,
            JsonSerializer.Serialize(remote, new JsonSerializerOptions { WriteIndented = true }),
            ct);

        // 6) Só limpa o cache de staging DEPOIS que toda a atualização terminou com sucesso!
        // Se pausar, fechar o app ou cair a internet antes daqui, todos os .bin e .gz.part ficam salvos para retomar.
        try { if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true); } catch { }

        onProgress(100.0, totalDownloadBytes, totalDownloadBytes, 0, 0, $"Versão {remote.Version} pronta para jogar!");
    }

    private async Task DownloadAndVerifyChunkResumableAsync(
        ManifestChunk chunk,
        string partGzPath,
        string destinationRawPath,
        Action<long> onCachedPartResumed,
        Action<long> onNetworkBytesDelta,
        CancellationToken ct)
    {
        Exception? lastErr = null;
        bool reportedInitialPart = false;
        long totalReportedForThisChunk = 0;

        for (int attempt = 1; attempt <= MaxRetriesPerChunk; attempt++)
        {
            try
            {
                long existingPartLen = File.Exists(partGzPath) ? new FileInfo(partGzPath).Length : 0;

                // Se o .gz.part já está maior que o esperado (corrompido), reinicia este chunk
                if (existingPartLen > chunk.CompressedSize && chunk.CompressedSize > 0)
                {
                    try { File.Delete(partGzPath); } catch { }
                    existingPartLen = 0;
                }

                if (existingPartLen > 0 && !reportedInitialPart)
                {
                    reportedInitialPart = true;
                    totalReportedForThisChunk += existingPartLen;
                    onCachedPartResumed(existingPartLen);
                }

                // Se ainda faltam bytes do .gz.part, baixa (ou retoma com HTTP Range) direto no disco
                if (existingPartLen < chunk.CompressedSize || chunk.CompressedSize <= 0)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, chunk.Url);
                    if (existingPartLen > 0)
                        req.Headers.Range = new RangeHeaderValue(existingPartLen, null);

                    using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

                    if (resp.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
                    {
                        // Arquivo parcial fora de faixa: reinicia do zero
                        try { File.Delete(partGzPath); } catch { }
                        if (totalReportedForThisChunk > 0)
                        {
                            onNetworkBytesDelta(-totalReportedForThisChunk);
                            totalReportedForThisChunk = 0;
                        }
                        existingPartLen = 0;
                        continue;
                    }

                    resp.EnsureSuccessStatusCode();

                    bool isPartial = resp.StatusCode == HttpStatusCode.PartialContent && existingPartLen > 0;
                    if (!isPartial && existingPartLen > 0)
                    {
                        // Servidor devolveu 200 OK completo: ajusta contador e sobrescreve do início
                        onNetworkBytesDelta(-totalReportedForThisChunk);
                        totalReportedForThisChunk = 0;
                        existingPartLen = 0;
                    }

                    using var netStream = await resp.Content.ReadAsStreamAsync(ct);
                    using var partFs = new FileStream(
                        partGzPath,
                        isPartial ? FileMode.Append : FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        65536,
                        useAsync: true);

                    byte[] buffer = new byte[65536];
                    int read;
                    while ((read = await netStream.ReadAsync(buffer, ct)) > 0)
                    {
                        await partFs.WriteAsync(buffer.AsMemory(0, read), ct);
                        totalReportedForThisChunk += read;
                        onNetworkBytesDelta(read);
                    }
                    await partFs.FlushAsync(ct);
                }

                // Descomprime do disco (.gz.part -> .bin.tmp) e valida SHA-256
                string tmpRaw = destinationRawPath + ".tmp";
                using (var partRead = new FileStream(partGzPath, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, useAsync: true))
                using (var gz = new GZipStream(partRead, CompressionMode.Decompress))
                using (var fs = new FileStream(tmpRaw, FileMode.Create, FileAccess.Write, FileShare.None, 131072, useAsync: true))
                {
                    await gz.CopyToAsync(fs, ct);
                }

                string actualSha = await ComputeFileSha256Async(tmpRaw, ct);
                if (!string.Equals(actualSha, chunk.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(tmpRaw); } catch { }
                    try { File.Delete(partGzPath); } catch { }
                    if (totalReportedForThisChunk > 0)
                    {
                        onNetworkBytesDelta(-totalReportedForThisChunk);
                        totalReportedForThisChunk = 0;
                    }
                    throw new InvalidDataException($"Hash SHA-256 inválido para {chunk.AssetName}: esperado {chunk.Sha256}, obtido {actualSha}");
                }

                File.Move(tmpRaw, destinationRawPath, true);
                try { File.Delete(partGzPath); } catch { }
                return;
            }
            catch (OperationCanceledException)
            {
                // Mantém o .gz.part salvo em disco exatamente até o byte baixado para retomar depois!
                throw;
            }
            catch (Exception ex) when (attempt < MaxRetriesPerChunk && !ct.IsCancellationRequested)
            {
                // Mantém o .gz.part intacto em quedas de rede para a próxima tentativa já usar HTTP Range!
                lastErr = ex;
                await Task.Delay(attempt * 1200, ct);
            }
        }

        throw lastErr ?? new IOException($"Falha ao baixar chunk {chunk.AssetName}");
    }

    private static async Task AssembleFileAtomicallyAsync(
        string installDir,
        string stagingDir,
        ManifestFile rf,
        DeltaPlan plan,
        CancellationToken ct)
    {
        string targetPath = ResolveSafePath(installDir, rf.Path);
        string? parentDir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(parentDir)) Directory.CreateDirectory(parentDir);

        string tempOut = targetPath + ".portal_tmp";
        plan.IntactLocalChunkIndicesByFile.TryGetValue(rf.Path, out var intact);

        FileStream? oldFs = (intact != null && intact.Count > 0 && File.Exists(targetPath))
            ? new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.Read)
            : null;

        try
        {
            using (var outFs = new FileStream(tempOut, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true))
            {
                foreach (var ch in rf.Chunks.OrderBy(c => c.Index))
                {
                    ct.ThrowIfCancellationRequested();
                    if (ch.Size <= 0) continue;

                    if (oldFs != null && intact != null && intact.Contains(ch.Index))
                    {
                        oldFs.Seek(ch.Offset, SeekOrigin.Begin);
                        await CopyExactBytesAsync(oldFs, outFs, ch.Size, ct);
                    }
                    else
                    {
                        string chunkFile = Path.Combine(stagingDir, $"{ch.Sha256}.bin");
                        using var chunkFs = new FileStream(chunkFile, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, true);
                        await chunkFs.CopyToAsync(outFs, ct);
                    }
                }
            }
        }
        finally
        {
            oldFs?.Dispose();
        }

        File.Move(tempOut, targetPath, true);
    }

    private static async Task CopyExactBytesAsync(Stream src, Stream dst, int count, CancellationToken ct)
    {
        byte[] buf = new byte[65536];
        int remaining = count;
        while (remaining > 0)
        {
            int toRead = Math.Min(buf.Length, remaining);
            int n = await src.ReadAsync(buf.AsMemory(0, toRead), ct);
            if (n <= 0) throw new EndOfStreamException("Fim inesperado ao reaproveitar chunk local.");
            await dst.WriteAsync(buf.AsMemory(0, n), ct);
            remaining -= n;
        }
    }

    private static async Task<HashSet<int>> FindIntactLocalChunksAsync(string localPath, ManifestFile rf, CancellationToken ct)
    {
        var intact = new HashSet<int>();
        using var fs = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, true);
        long localLen = fs.Length;

        foreach (var ch in rf.Chunks)
        {
            ct.ThrowIfCancellationRequested();
            if (ch.Offset + ch.Size > localLen) continue;
            if (ch.Size <= 0) { intact.Add(ch.Index); continue; }

            fs.Seek(ch.Offset, SeekOrigin.Begin);
            byte[] buf = new byte[ch.Size];
            int totalRead = 0;
            while (totalRead < ch.Size)
            {
                int n = await fs.ReadAsync(buf.AsMemory(totalRead, ch.Size - totalRead), ct);
                if (n <= 0) break;
                totalRead += n;
            }
            if (totalRead != ch.Size) continue;

            string sha = Convert.ToHexString(SHA256.HashData(buf)).ToLowerInvariant();
            if (string.Equals(sha, ch.Sha256, StringComparison.OrdinalIgnoreCase))
                intact.Add(ch.Index);
        }
        return intact;
    }

    private static void AddFileFullyToPlan(DeltaPlan plan, ManifestFile rf)
    {
        plan.FilesToPatch++;
        plan.FilesNeedingUpdate.Add(rf);
        foreach (var ch in rf.Chunks)
        {
            if (ch.Size > 0)
            {
                plan.ChunksToDownload++;
                plan.DownloadCompressedBytes += ch.CompressedSize;
            }
        }
    }

    private static async Task<string> ComputeFileSha256Async(string filePath, CancellationToken ct)
    {
        using var sha = SHA256.Create();
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, true);
        byte[] hash = await sha.ComputeHashAsync(fs, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Calcula média suavizada (EMA) da velocidade real de rede (ignorando bytes pulados do cache)
    /// para gerar uma previsão de tempo restante (ETA) estável e precisa.
    /// </summary>
    private sealed class RollingSpeedTracker
    {
        private readonly object _lock = new();
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private long _totalNetBytes;
        private long _lastSampleBytes;
        private double _lastSampleSec;
        private double _emaSpeedBps;

        public void AddNetworkBytes(long bytes)
        {
            if (bytes <= 0) return;
            Interlocked.Add(ref _totalNetBytes, bytes);
        }

        public double GetAverageSpeedBytesPerSec()
        {
            lock (_lock)
            {
                double nowSec = _sw.Elapsed.TotalSeconds;
                long curBytes = Interlocked.Read(ref _totalNetBytes);
                if (nowSec < 0.25 || curBytes <= 0) return _emaSpeedBps;

                double dt = nowSec - _lastSampleSec;
                if (dt >= 0.5)
                {
                    double instSpeed = (curBytes - _lastSampleBytes) / dt;
                    double overallAvg = curBytes / nowSec;
                    if (_emaSpeedBps <= 0)
                        _emaSpeedBps = overallAvg;
                    else
                        // Mistura suave: 35% velocidade recente + 65% média suavizada
                        _emaSpeedBps = (_emaSpeedBps * 0.65) + (instSpeed * 0.35);

                    _lastSampleBytes = curBytes;
                    _lastSampleSec = nowSec;
                }
                else if (_emaSpeedBps <= 0)
                {
                    _emaSpeedBps = curBytes / nowSec;
                }

                return _emaSpeedBps;
            }
        }
    }

    private static void ReportDownloadProgress(
        long downloaded,
        long total,
        RollingSpeedTracker speedTracker,
        string status,
        Action<double, long, long, double, double, string> onProgress)
    {
        long clampedDone = total > 0 ? Math.Min(downloaded, total) : downloaded;
        double pct = total > 0 ? Math.Min(90.0, clampedDone * 90.0 / total) : 90.0;
        double avgSpeed = speedTracker.GetAverageSpeedBytesPerSec();
        long remaining = Math.Max(0, total - clampedDone);
        double etaSec = avgSpeed > 2048 ? (remaining / avgSpeed) : -1;
        onProgress(pct, clampedDone, total, avgSpeed, etaSec, status);
    }

    private static string ResolveSafePath(string rootDir, string relativePath)
    {
        string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        string fullRoot = Path.GetFullPath(rootDir);
        string fullTarget = Path.GetFullPath(Path.Combine(fullRoot, normalized));
        if (!fullTarget.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Caminho inválido no manifesto: {relativePath}");
        return fullTarget;
    }
}
