using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using PlanetDiscoverPortal.Models;
using PlanetDiscoverPortal.Services;

// Uso: DeltaE2E <baseUrl> <installDir> <scenario>
//   scenario: update <ver>        -> baixa manifest.v2.json de <baseUrl>/<ver>/ e aplica (como o Portal)
//             strip-state         -> remove localState do manifesto instalado (simula instalação do launcher antigo)
//             corrupt <relpath>   -> altera 1 byte do arquivo preservando tamanho e data (simula arquivo mexido)
//             verify <buildDir>   -> compara SHA-256 de cada arquivo instalado com o build original
var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
string baseUrl = args[0], install = args[1], cmd = args[2];

if (cmd == "update")
{
    string ver = args[3];
    var json = await http.GetStringAsync($"{baseUrl}/{ver}/manifest.v2.json");
    var remote = JsonSerializer.Deserialize<DeltaManifest>(json)!;
    var engine = new DeltaPatchEngine(http);
    var sw = Stopwatch.StartNew();
    bool force = args.Length > 4 && args[4] == "force";
    var cts = new CancellationTokenSource();
    if (args.Length > 4 && args[4].StartsWith("cancel:")) cts.CancelAfter(int.Parse(args[4].Substring(7)));
    var plan = await engine.AnalyzeDeltaAsync(install, remote, force, null, CancellationToken.None);
    double tAnalyze = sw.Elapsed.TotalSeconds;
    Console.WriteLine($"[plan] up-to-date files={plan.FilesUpToDate} patch files={plan.FilesToPatch} reuse-chunks={plan.ChunksReusedLocally} ({plan.ReusedLocalBytes / 1048576} MB) download chunks={plan.ChunksToDownload} = {plan.DownloadCompressedBytes / 1048576.0:0.0} MB gz | obsolete={plan.ObsoleteRelativePaths.Count} | analyze {tAnalyze:0.0}s");
    long net = 0;
    try
    {
        await engine.ApplyDeltaUpdateAsync(install, remote, plan, (pct, done, total, speed, eta, msg) => net = done, cts.Token);
    }
    catch (OperationCanceledException) { Console.WriteLine($"[cancelled] network so far {net / 1048576.0:0.0} MB; staged={Directory.GetFiles(Path.Combine(install, DeltaPatchEngine.StagingDirName)).Length} files"); return; }
    catch (LocalDataMismatchException ex)
    {
        Console.WriteLine($"[mismatch] {ex.Message} -> reparo com verificação completa");
        var plan2 = await engine.AnalyzeDeltaAsync(install, remote, true, null, CancellationToken.None);
        Console.WriteLine($"[repair plan] patch files={plan2.FilesToPatch} download={plan2.DownloadCompressedBytes / 1048576.0:0.0} MB");
        await engine.ApplyDeltaUpdateAsync(install, remote, plan2, (pct, done, total, speed, eta, msg) => net = done, CancellationToken.None);
    }
    Console.WriteLine($"[done] {sw.Elapsed.TotalSeconds:0.0}s total, network {net / 1048576.0:0.0} MB");
}
else if (cmd == "strip-state")
{
    string p = Path.Combine(install, DeltaPatchEngine.InstalledManifestFileName);
    var m = JsonSerializer.Deserialize<DeltaManifest>(File.ReadAllText(p))!;
    m.LocalState = null;
    File.WriteAllText(p, JsonSerializer.Serialize(m));
    Console.WriteLine("[strip-state] localState removido");
}
else if (cmd == "corrupt")
{
    string f = Path.Combine(install, args[3]);
    var mt = File.GetLastWriteTimeUtc(f);
    using (var fs = new FileStream(f, FileMode.Open, FileAccess.ReadWrite)) { fs.Position = fs.Length / 5; int b = fs.ReadByte(); fs.Position = fs.Length / 5; fs.WriteByte((byte)(b ^ 0xFF)); }
    File.SetLastWriteTimeUtc(f, mt);
    Console.WriteLine("[corrupt] 1 byte alterado em " + args[3]);
}
else if (cmd == "verify")
{
    string src = args[3];
    int bad = 0, n = 0;
    foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
    {
        string rel = Path.GetRelativePath(src, f);
        string dst = Path.Combine(install, rel);
        n++;
        if (!File.Exists(dst)) { Console.WriteLine("MISSING " + rel); bad++; continue; }
        string h1 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))), h2 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dst)));
        if (h1 != h2) { Console.WriteLine("DIFF " + rel); bad++; }
    }
    foreach (var f in Directory.GetFiles(install, "*", SearchOption.AllDirectories))
    {
        string rel = Path.GetRelativePath(install, f);
        if (rel.StartsWith(".portal") || rel.EndsWith(".portal_tmp")) continue;
        if (!File.Exists(Path.Combine(src, rel))) { Console.WriteLine("EXTRA " + rel); bad++; }
    }
    Console.WriteLine($"[verify] {n} arquivos, {bad} problemas");
    Environment.Exit(bad == 0 ? 0 : 1);
}
