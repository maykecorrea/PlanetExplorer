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
/// Motor de atualização diferencial (Delta Patcher) por blocos SHA-256 de conteúdo variável (CDC).
/// - Os arquivos do build são cortados em blocos de ~1 MB por CONTEÚDO (não por posição): se algo é inserido/removido
///   no meio de um arquivo Unity gigante (resources.assets.resS), só os blocos vizinhos mudam.
/// - Reaproveita qualquer bloco que já exista no disco (índice sha256 -> arquivo/offset), venha de onde vier.
/// - Baixa SOMENTE os blocos que faltam, em paralelo, via HTTP Range dentro de "packs" (poucos arquivos grandes no GitHub Releases).
/// - Valida SHA-256 de cada bloco e de cada arquivo final, monta tudo em .portal_tmp e só então troca (rename) os arquivos.
/// - Ainda entende o manifesto schema 1 (blocos fixos, 1 URL por bloco) como fallback.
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


    // =====================================================================================
    //  ANÁLISE: descobre o que realmente precisa ser baixado
    // =====================================================================================
    public async Task<DeltaPlan> AnalyzeDeltaAsync(
        string installDir,
        DeltaManifest remote,
        bool forceFullHashCheck,
        IProgress<(double percent, string status)>? progress,
        CancellationToken ct)
    {
        var plan = new DeltaPlan { TotalGameBytes = remote.TotalBytes };
        var installed = ReadInstalledManifest(installDir);
        var installedByPath = new Dictionary<string, ManifestFile>(StringComparer.OrdinalIgnoreCase);
        if (installed != null)
            foreach (var f in installed.Files) installedByPath.TryAdd(f.Path, f);
        var localState = installed?.LocalState != null
            ? new Dictionary<string, LocalFileState>(installed.LocalState, StringComparer.OrdinalIgnoreCase)
            : null;

        bool IsTrusted(string rel, FileInfo info) =>
            localState != null && localState.TryGetValue(rel, out var ls) && installedByPath.ContainsKey(rel) &&
            info.Length == ls.Size && info.LastWriteTimeUtc.Ticks == ls.MtimeTicks;

        var remotePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var needed = new List<ManifestFile>();
        var untrusted = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // arquivos locais que precisam ser varridos

        // ---- Passo 1: classifica cada arquivo (em dia / precisa atualizar) sem ler o conteúdo sempre que possível
        for (int i = 0; i < remote.Files.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var rf = remote.Files[i];
            remotePaths.Add(rf.Path);
            if (i % 12 == 0)
                progress?.Report((i * 40.0 / Math.Max(1, remote.Files.Count), $"Verificando arquivos ({i + 1}/{remote.Files.Count})..."));

            string localPath = ResolveSafePath(installDir, rf.Path);
            if (!File.Exists(localPath)) { needed.Add(rf); continue; }

            var info = new FileInfo(localPath);
            bool trusted = !forceFullHashCheck && IsTrusted(rf.Path, info);
            bool sameAsInstalled = installedByPath.TryGetValue(rf.Path, out var pf) &&
                                   string.Equals(pf.Sha256, rf.Sha256, StringComparison.OrdinalIgnoreCase) &&
                                   info.Length == rf.Size;

            // Arquivo igual ao da versão instalada e intocado (tamanho + data) -> em dia, zero leitura de disco.
            // (Instalações antigas, sem localState, mantêm o comportamento anterior: confia em hash+tamanho do manifesto.)
            if (!forceFullHashCheck && sameAsInstalled && (localState == null || trusted))
            {
                plan.FilesUpToDate++;
                plan.ChunksReusedLocally += rf.Chunks.Count;
                continue;
            }

            if (info.Length == rf.Size && rf.Chunks.Count <= 1)
            {
                string localSha = await ComputeFileSha256Async(localPath, ct);
                if (string.Equals(localSha, rf.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    plan.FilesUpToDate++;
                    plan.ChunksReusedLocally += rf.Chunks.Count;
                    continue;
                }
            }

            needed.Add(rf);
            if (!trusted) untrusted.Add(rf.Path);
        }

        // ---- Passo 2: índice "sha256 do bloco -> onde ele já está no disco"
        var index = plan.LocalIndex;
        if (localState != null && !forceFullHashCheck)
        {
            foreach (var pf in installedByPath.Values)
            {
                string p = ResolveSafePath(installDir, pf.Path);
                if (!File.Exists(p)) continue;
                if (!IsTrusted(pf.Path, new FileInfo(p))) continue;
                foreach (var ch in pf.Chunks)
                    if (ch.Size > 0 && !string.IsNullOrWhiteSpace(ch.Sha256))
                        index.TryAdd(ch.Sha256, new LocalChunkSource { RelativePath = pf.Path, Offset = ch.Offset, Size = ch.Size });
            }
        }

        // Arquivos locais não confiáveis (primeira atualização após migrar de launcher antigo, arquivo mexido, reparo):
        // varre o arquivo local com o MESMO chunker do publicador, achando blocos idênticos mesmo que tenham mudado de posição.
        var inPlace = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase); // path -> "offset:sha"
        int scanned = 0;
        foreach (var rf in needed)
        {
            ct.ThrowIfCancellationRequested();
            if (!untrusted.Contains(rf.Path) || rf.Size == 0) continue;
            string localPath = ResolveSafePath(installDir, rf.Path);
            if (!File.Exists(localPath) || new FileInfo(localPath).Length == 0) continue;

            scanned++;
            progress?.Report((40.0 + Math.Min(55.0, scanned * 5.0), $"Analisando blocos locais: {Path.GetFileName(rf.Path)}..."));

            var placements = new HashSet<string>();
            if (remote.Chunking != null && remote.Chunking.Min > 0)
            {
                foreach (var sc in await GearChunker.ScanFileAsync(localPath, remote.Chunking, ct))
                {
                    index.TryAdd(sc.Sha256, new LocalChunkSource { RelativePath = rf.Path, Offset = sc.Offset, Size = sc.Size });
                    placements.Add($"{sc.Offset}:{sc.Sha256}");
                }
            }
            else
            {
                // Manifesto schema 1 (blocos fixos): só vale o bloco na mesma posição
                foreach (int idx in await FindIntactLocalChunksAsync(localPath, rf, ct))
                {
                    var ch = rf.Chunks.First(c => c.Index == idx);
                    index.TryAdd(ch.Sha256, new LocalChunkSource { RelativePath = rf.Path, Offset = ch.Offset, Size = ch.Size });
                    placements.Add($"{ch.Offset}:{ch.Sha256}");
                }
            }
            inPlace[rf.Path] = placements;
        }

        // ---- Passo 3: o que falta de verdade
        var countedMissing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rf in needed)
        {
            string localPath = ResolveSafePath(installDir, rf.Path);

            // Arquivo local já tem todos os blocos nas posições certas (ex.: só a data mudou) -> nada a fazer
            if (inPlace.TryGetValue(rf.Path, out var pl) && File.Exists(localPath) && new FileInfo(localPath).Length == rf.Size &&
                rf.Chunks.Where(c => c.Size > 0).All(c => pl.Contains($"{c.Offset}:{c.Sha256}")))
            {
                plan.FilesUpToDate++;
                plan.ChunksReusedLocally += rf.Chunks.Count;
                continue;
            }

            plan.FilesToPatch++;
            plan.FilesNeedingUpdate.Add(rf);
            foreach (var ch in rf.Chunks)
            {
                if (ch.Size <= 0) continue;
                if (index.ContainsKey(ch.Sha256))
                {
                    plan.ChunksReusedLocally++;
                    plan.ReusedLocalBytes += ch.Size;
                }
                else if (countedMissing.Add(ch.Sha256))
                {
                    plan.ChunksToDownload++;
                    plan.DownloadCompressedBytes += ch.CompressedSize;
                }
            }
        }

        if (installed != null)
        {
            foreach (var oldFile in installed.Files)
                if (!remotePaths.Contains(oldFile.Path))
                    plan.ObsoleteRelativePaths.Add(oldFile.Path);
        }

        progress?.Report((100, "Análise concluída."));
        return plan;
    }

    private static Dictionary<string, ManifestChunk> ComputeMissingChunks(DeltaPlan plan)
    {
        var missing = new Dictionary<string, ManifestChunk>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in plan.FilesNeedingUpdate)
            foreach (var ch in file.Chunks)
                if (ch.Size > 0 && !plan.LocalIndex.ContainsKey(ch.Sha256))
                    missing.TryAdd(ch.Sha256, ch);
        return missing;
    }

    private static bool IsStaged(string stagingDir, ManifestChunk c)
    {
        try
        {
            var fi = new FileInfo(Path.Combine(stagingDir, c.Sha256 + ".bin"));
            return fi.Exists && fi.Length == c.Size;
        }
        catch { return false; }
    }

    // =====================================================================================
    //  APLICAÇÃO: baixa só os blocos que faltam, monta tudo em arquivos temporários e troca de uma vez
    // =====================================================================================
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

        var missing = ComputeMissingChunks(plan);
        EnsureFreeSpace(installDir, plan, missing.Values);

        long totalDownloadBytes = missing.Values.Sum(c => (long)c.CompressedSize);
        long downloadedBytes = 0;
        var speedTracker = new RollingSpeedTracker();

        // Retomada: blocos já verificados em disco (.bin) contam como baixados
        var toDownload = new List<ManifestChunk>();
        foreach (var c in missing.Values)
        {
            if (IsStaged(stagingDir, c)) downloadedBytes += c.CompressedSize;
            else toDownload.Add(c);
        }
        if (downloadedBytes > 0)
            ReportDownloadProgress(downloadedBytes, totalDownloadBytes, speedTracker, "Retomando download...", onProgress);

        // ---- Download paralelo: schema 2 = faixas (HTTP Range) contíguas dentro dos packs; schema 1 = um arquivo .gz por bloco
        using var sem = new SemaphoreSlim(MaxConcurrentDownloads);
        var tasks = new List<Task>();

        foreach (var seg in BuildPackSegments(toDownload.Where(c => c.Pack >= 0)))
        {
            tasks.Add(Task.Run(async () =>
            {
                await sem.WaitAsync(ct);
                try
                {
                    await DownloadPackSegmentAsync(remote, seg, stagingDir, bytes =>
                    {
                        long done = Interlocked.Add(ref downloadedBytes, bytes);
                        speedTracker.AddNetworkBytes(bytes);
                        ReportDownloadProgress(done, totalDownloadBytes, speedTracker, "Baixando atualização...", onProgress);
                    }, ct);
                }
                finally { sem.Release(); }
            }, ct));
        }

        foreach (var chunk in toDownload.Where(c => c.Pack < 0 && !string.IsNullOrWhiteSpace(c.Url)))
        {
            tasks.Add(Task.Run(async () =>
            {
                await sem.WaitAsync(ct);
                try
                {
                    string chunkOut = Path.Combine(stagingDir, $"{chunk.Sha256}.bin");
                    string partPath = Path.Combine(stagingDir, $"{chunk.Sha256}.gz.part");
                    await DownloadAndVerifyChunkResumableAsync(
                        chunk, partPath, chunkOut,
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
                finally { sem.Release(); }
            }, ct));
        }

        await Task.WhenAll(tasks);

        // ---- Montagem em arquivos temporários (blocos locais + blocos novos), verificando o SHA-256 final de cada arquivo
        var staged = new List<(string tmp, string target)>();
        long assembleTotal = Math.Max(1, plan.FilesNeedingUpdate.Sum(f => f.Size));
        long assembled = 0;
        var handles = new Dictionary<string, FileStream>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var rf in plan.FilesNeedingUpdate)
            {
                ct.ThrowIfCancellationRequested();
                string target = ResolveSafePath(installDir, rf.Path);
                string tmp = target + ".portal_tmp";
                string? parent = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

                using (var outFs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.SequentialScan))
                using (var inc = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    var buf = new byte[1 << 20];
                    foreach (var ch in rf.Chunks.OrderBy(c => c.Index))
                    {
                        ct.ThrowIfCancellationRequested();
                        if (ch.Size <= 0) continue;

                        if (plan.LocalIndex.TryGetValue(ch.Sha256, out var src))
                        {
                            if (src.Size != ch.Size) throw new LocalDataMismatchException(rf.Path);
                            if (!handles.TryGetValue(src.RelativePath, out var srcFs))
                            {
                                srcFs = new FileStream(ResolveSafePath(installDir, src.RelativePath), FileMode.Open, FileAccess.Read,
                                    FileShare.ReadWrite | FileShare.Delete, 1 << 20, FileOptions.RandomAccess);
                                handles[src.RelativePath] = srcFs;
                            }
                            srcFs.Position = src.Offset;
                            int left = ch.Size;
                            while (left > 0)
                            {
                                int n = await srcFs.ReadAsync(buf.AsMemory(0, Math.Min(buf.Length, left)), ct);
                                if (n <= 0) throw new LocalDataMismatchException(rf.Path);
                                inc.AppendData(buf, 0, n);
                                await outFs.WriteAsync(buf.AsMemory(0, n), ct);
                                left -= n;
                            }
                        }
                        else
                        {
                            string binPath = Path.Combine(stagingDir, ch.Sha256 + ".bin");
                            using var binFs = new FileStream(binPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
                            int n;
                            while ((n = await binFs.ReadAsync(buf.AsMemory(0, buf.Length), ct)) > 0)
                            {
                                inc.AppendData(buf, 0, n);
                                await outFs.WriteAsync(buf.AsMemory(0, n), ct);
                            }
                        }

                        assembled += ch.Size;
                        onProgress(90.0 + 9.0 * Math.Min(1.0, assembled / (double)assembleTotal), totalDownloadBytes, totalDownloadBytes, 0, -1,
                            $"Aplicando patch: {Path.GetFileName(rf.Path)}");
                    }

                    string finalSha = Convert.ToHexString(inc.GetHashAndReset()).ToLowerInvariant();
                    if (!string.Equals(finalSha, rf.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        outFs.Dispose();
                        try { File.Delete(tmp); } catch { }
                        throw new LocalDataMismatchException(rf.Path);
                    }
                }
                staged.Add((tmp, target));
            }
        }
        catch
        {
            foreach (var h in handles.Values) h.Dispose();
            handles.Clear();
            foreach (var (tmp, _) in staged) { try { File.Delete(tmp); } catch { } }
            throw;
        }
        foreach (var h in handles.Values) h.Dispose();
        handles.Clear();

        // ---- Troca atômica (renomeia todos de uma vez: só aqui o jogo instalado muda)
        foreach (var (tmp, target) in staged)
            File.Move(tmp, target, true);

        // ---- Remove arquivos obsoletos
        foreach (string rel in plan.ObsoleteRelativePaths)
        {
            string obsoletePath = ResolveSafePath(installDir, rel);
            if (File.Exists(obsoletePath))
            {
                try { File.Delete(obsoletePath); } catch { }
            }
        }

        // ---- Grava o manifesto instalado + tamanho/data de cada arquivo (para a próxima atualização não reler o disco)
        var state = new Dictionary<string, LocalFileState>(StringComparer.OrdinalIgnoreCase);
        foreach (var rf in remote.Files)
        {
            try
            {
                var fi = new FileInfo(ResolveSafePath(installDir, rf.Path));
                if (fi.Exists) state[rf.Path] = new LocalFileState { Size = fi.Length, MtimeTicks = fi.LastWriteTimeUtc.Ticks };
            }
            catch { }
        }
        string installedManifestPath = Path.Combine(installDir, InstalledManifestFileName);
        string installedTmp = installedManifestPath + ".tmp";
        remote.LocalState = state;
        try
        {
            await File.WriteAllTextAsync(installedTmp, JsonSerializer.Serialize(remote), ct);
        }
        finally { remote.LocalState = null; }
        File.Move(installedTmp, installedManifestPath, true);

        // Só limpa o cache de staging DEPOIS que tudo terminou com sucesso (pausar/cair a rede mantém os blocos baixados)
        try { if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true); } catch { }

        onProgress(100.0, totalDownloadBytes, totalDownloadBytes, 0, 0, $"Versão {remote.Version} pronta para jogar!");
    }

    private static void EnsureFreeSpace(string installDir, DeltaPlan plan, IEnumerable<ManifestChunk> missing)
    {
        try
        {
            string root = Path.GetPathRoot(Path.GetFullPath(installDir)) ?? "";
            if (string.IsNullOrEmpty(root)) return;
            long free = new DriveInfo(root).AvailableFreeSpace;
            long need = plan.FilesNeedingUpdate.Sum(f => f.Size) + missing.Sum(c => (long)c.Size) + 256L * 1024 * 1024;
            if (free < need)
                throw new IOException($"Espaço em disco insuficiente: a atualização precisa de ~{need / (1024 * 1024)} MB livres temporariamente (há {free / (1024 * 1024)} MB).");
        }
        catch (IOException) { throw; }
        catch { /* DriveInfo indisponível (ex.: caminho de rede) — segue sem checar */ }
    }

    // =====================================================================================
    //  Download de faixas dos packs (schema 2)
    // =====================================================================================
    private const long MaxSegmentCompressedBytes = 24L * 1024 * 1024;

    /// <summary>Agrupa blocos vizinhos do mesmo pack em faixas contíguas (uma requisição HTTP Range cada).</summary>
    private static List<List<ManifestChunk>> BuildPackSegments(IEnumerable<ManifestChunk> chunks)
    {
        var result = new List<List<ManifestChunk>>();
        List<ManifestChunk>? cur = null;
        long curBytes = 0;
        foreach (var c in chunks.OrderBy(c => c.Pack).ThenBy(c => c.PackOffset))
        {
            var last = cur?[^1];
            bool contiguous = last != null && last.Pack == c.Pack && last.PackOffset + last.CompressedSize == c.PackOffset;
            if (cur == null || !contiguous || curBytes + c.CompressedSize > MaxSegmentCompressedBytes)
            {
                cur = new List<ManifestChunk>();
                result.Add(cur);
                curBytes = 0;
            }
            cur.Add(c);
            curBytes += c.CompressedSize;
        }
        return result;
    }

    private async Task DownloadPackSegmentAsync(
        DeltaManifest remote,
        List<ManifestChunk> segment,
        string stagingDir,
        Action<long> onChunkDone,
        CancellationToken ct)
    {
        Exception? lastErr = null;
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int attempt = 1; attempt <= MaxRetriesPerChunk; attempt++)
        {
            try
            {
                // só os blocos que ainda não foram salvos (uma tentativa anterior pode ter concluído parte da faixa)
                var todo = segment.Where(c => !done.Contains(c.Sha256) && !IsStaged(stagingDir, c)).ToList();
                if (todo.Count == 0) return;

                // quebra em sub-faixas contíguas
                var runs = new List<List<ManifestChunk>>();
                foreach (var c in todo)
                {
                    var last = runs.Count > 0 ? runs[^1][^1] : null;
                    if (last != null && last.PackOffset + last.CompressedSize == c.PackOffset) runs[^1].Add(c);
                    else runs.Add(new List<ManifestChunk> { c });
                }

                foreach (var run in runs)
                {
                    var pack = remote.Packs[run[0].Pack];
                    long start = run[0].PackOffset;
                    long end = run[^1].PackOffset + run[^1].CompressedSize - 1;

                    using var req = new HttpRequestMessage(HttpMethod.Get, pack.Url);
                    req.Headers.Range = new RangeHeaderValue(start, end);
                    using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                    if (resp.StatusCode != HttpStatusCode.PartialContent)
                    {
                        if (resp.StatusCode == HttpStatusCode.OK)
                            throw new IOException("O servidor não aceitou download parcial (HTTP Range).");
                        resp.EnsureSuccessStatusCode();
                    }

                    using var net = await resp.Content.ReadAsStreamAsync(ct);
                    foreach (var c in run)
                    {
                        byte[] comp = new byte[c.CompressedSize];
                        await net.ReadExactlyAsync(comp.AsMemory(), ct);

                        byte[] raw = new byte[c.Size];
                        using (var ms = new MemoryStream(comp))
                        using (var gz = new GZipStream(ms, CompressionMode.Decompress))
                            await gz.ReadExactlyAsync(raw.AsMemory(), ct);

                        string sha = Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
                        if (!string.Equals(sha, c.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException($"Hash SHA-256 inválido num bloco do pack {pack.Name} (offset {c.PackOffset}).");

                        string tmp = Path.Combine(stagingDir, c.Sha256 + ".bin.tmp");
                        await File.WriteAllBytesAsync(tmp, raw, ct);
                        File.Move(tmp, Path.Combine(stagingDir, c.Sha256 + ".bin"), true);
                        done.Add(c.Sha256);
                        onChunkDone(c.CompressedSize);
                    }
                }
                return;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (attempt < MaxRetriesPerChunk && !ct.IsCancellationRequested)
            {
                lastErr = ex;
                await Task.Delay(attempt * 1200, ct);
            }
        }

        throw lastErr ?? new IOException("Falha ao baixar faixa do pack.");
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
            if (ch.Size <= 0) continue;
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
            if (string.Equals(sha, ch.Sha256, StringComparison.OrdinalIgnoreCase)) intact.Add(ch.Index);
        }
        return intact;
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

/// <summary>Um bloco "local" não bateu com o hash esperado (arquivo mexido fora do Portal). Rodar de novo com verificação completa resolve.</summary>
public sealed class LocalDataMismatchException : Exception
{
    public string RelativePath { get; }
    public LocalDataMismatchException(string relativePath)
        : base($"Arquivo local inconsistente: {relativePath}") { RelativePath = relativePath; }
}
