using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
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
    private const int MaxConcurrentDownloads = 6;
    private const int MaxRetriesPerChunk = 3;

    private readonly HttpClient _http;

    public DeltaPatchEngine(HttpClient http)
    {
        _http = http;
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
        Action<double, long, long, double, string> onProgress,
        CancellationToken ct)
    {
        Directory.CreateDirectory(installDir);
        string stagingDir = Path.Combine(installDir, ".portal_staging_chunks");
        Directory.CreateDirectory(stagingDir);

        try
        {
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
            long downloadedBytes = 0;
            var sw = Stopwatch.StartNew();

            // 2) Download paralelo com validação SHA-256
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
                            ReportDownloadProgress(done, totalDownloadBytes, sw, $"Reaproveitando cache {chunk.AssetName}...", onProgress);
                            return;
                        }
                    }

                    await DownloadAndVerifyChunkAsync(chunk, chunkOut, bytesDelta =>
                    {
                        long done = Interlocked.Add(ref downloadedBytes, bytesDelta);
                        ReportDownloadProgress(done, totalDownloadBytes, sw, $"Baixando {chunk.AssetName}...", onProgress);
                    }, ct);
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
                onProgress(assemblePct, totalDownloadBytes, totalDownloadBytes, 0, $"Aplicando patch: {rf.Path}");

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

            onProgress(100.0, totalDownloadBytes, totalDownloadBytes, 0, $"Versão {remote.Version} pronta para jogar!");
        }
        finally
        {
            try { if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true); } catch { }
        }
    }

    private async Task DownloadAndVerifyChunkAsync(
        ManifestChunk chunk,
        string destinationRawPath,
        Action<long> onBytesDownloaded,
        CancellationToken ct)
    {
        Exception? lastErr = null;
        for (int attempt = 1; attempt <= MaxRetriesPerChunk; attempt++)
        {
            long reportedThisAttempt = 0;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, chunk.Url);
                using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();

                using var netStream = await resp.Content.ReadAsStreamAsync(ct);
                using var msGz = new MemoryStream(Math.Max(4096, chunk.CompressedSize));
                byte[] buffer = new byte[65536];
                int read;
                while ((read = await netStream.ReadAsync(buffer, ct)) > 0)
                {
                    msGz.Write(buffer, 0, read);
                    reportedThisAttempt += read;
                    onBytesDownloaded(read);
                }

                msGz.Position = 0;
                string tmpRaw = destinationRawPath + ".tmp";
                using (var gz = new GZipStream(msGz, CompressionMode.Decompress))
                using (var fs = File.Create(tmpRaw))
                {
                    await gz.CopyToAsync(fs, ct);
                }

                string actualSha = await ComputeFileSha256Async(tmpRaw, ct);
                if (!string.Equals(actualSha, chunk.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(tmpRaw); } catch { }
                    throw new InvalidDataException($"Hash SHA-256 inválido para {chunk.AssetName}: esperado {chunk.Sha256}, obtido {actualSha}");
                }

                File.Move(tmpRaw, destinationRawPath, true);
                return;
            }
            catch (Exception ex) when (attempt < MaxRetriesPerChunk && !ct.IsCancellationRequested)
            {
                if (reportedThisAttempt > 0) onBytesDownloaded(-reportedThisAttempt);
                lastErr = ex;
                await Task.Delay(attempt * 900, ct);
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

    private static void ReportDownloadProgress(
        long downloaded,
        long total,
        Stopwatch sw,
        string status,
        Action<double, long, long, double, string> onProgress)
    {
        double pct = total > 0 ? Math.Min(90.0, downloaded * 90.0 / total) : 90.0;
        double speed = sw.Elapsed.TotalSeconds > 0.25 ? downloaded / sw.Elapsed.TotalSeconds : 0;
        onProgress(pct, downloaded, total, speed, status);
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
