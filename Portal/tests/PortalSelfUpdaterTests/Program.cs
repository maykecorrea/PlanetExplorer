using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PlanetDiscoverPortal.Models;
using PlanetDiscoverPortal.Services;

int passed = 0;
int failed = 0;

async Task RunTest(string name, Func<Task> body)
{
    try
    {
        await body();
        passed++;
        Console.WriteLine($"[PASS] {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"[FAIL] {name}: {ex.Message}");
    }
}

void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

byte[] MakeValidPayload(byte seed, int sizeBytes = 300 * 1024)
{
    var data = new byte[sizeBytes];
    for (int i = 0; i < data.Length; i++)
        data[i] = (byte)((i * 31 + seed) & 0xFF);
    return data;
}

string Sha256Hex(byte[] bytes)
{
    return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

string MakeTempDir(string tag)
{
    string dir = Path.Combine(Path.GetTempPath(), $"pd_portal_test_{tag}_{Guid.NewGuid():N}");
    Directory.CreateDirectory(dir);
    return dir;
}

HttpResponseMessage BinaryResponse(HttpMethod method, byte[] payload, HttpStatusCode status = HttpStatusCode.OK)
{
    var resp = new HttpResponseMessage(status);
    if (method == HttpMethod.Head)
    {
        resp.Content = new ByteArrayContent(Array.Empty<byte>());
        resp.Content.Headers.ContentLength = payload.Length;
    }
    else
    {
        resp.Content = new ByteArrayContent(payload);
        resp.Content.Headers.ContentLength = payload.Length;
    }
    return resp;
}

HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK)
{
    return new HttpResponseMessage(status)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };
}

// =========================================================================
// TEST 1: SemVer parsing & strict monotonic comparison
// =========================================================================
await RunTest("SemVer parsing & strict monotonic upgrade check", () =>
{
    Assert(PortalSelfUpdater.IsNewerVersion("1.0.16", "1.0.15"), "1.0.16 must be newer than 1.0.15");
    Assert(!PortalSelfUpdater.IsNewerVersion("1.0.16", "1.0.16"), "Same version must NOT trigger update loop");
    Assert(!PortalSelfUpdater.IsNewerVersion("1.0.15", "1.0.16"), "Older version must NOT trigger downgrade");
    Assert(PortalSelfUpdater.IsNewerVersion("portal-v1.0.17", "1.0.16"), "portal-v prefix must parse cleanly");
    Assert(PortalSelfUpdater.ParseVersion("invalid") == null, "Invalid version must return null");
    return Task.CompletedTask;
});

// =========================================================================
// TEST 2: Primary setupUrl 404 -> Auto-failover to fallbackSetupUrl + SHA-256
// =========================================================================
await RunTest("Primary setupUrl 404 automatically fails over to fallbackSetupUrl with SHA-256 verification", async () =>
{
    byte[] goodSetup = MakeValidPayload(0x42);
    string sha = Sha256Hex(goodSetup);
    int primaryHits = 0;
    int fallbackHits = 0;

    var handler = new StubHttpHandler(req =>
    {
        string path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/portal-v1.0.17/PlanetDiscoverPortalSetup.exe"))
        {
            primaryHits++;
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
        if (path.EndsWith("/portal-latest/PlanetDiscoverPortalSetup.exe"))
        {
            fallbackHits++;
            return BinaryResponse(req.Method, goodSetup);
        }
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    });

    using var http = new HttpClient(handler);
    var updater = new PortalSelfUpdater(http, "https://mock.gh", "https://mock.api", TimeSpan.Zero);
    var rel = new PortalReleaseInfo
    {
        Version = "1.0.17",
        SetupUrl = "https://mock.gh/o/r/releases/download/portal-v1.0.17/PlanetDiscoverPortalSetup.exe",
        FallbackSetupUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortalSetup.exe",
        SetupSha256 = sha,
        SetupSize = goodSetup.Length
    };

    string tmp = MakeTempDir("t2");
    try
    {
        var result = await updater.DownloadVerifiedPackageAsync(rel, preferSetup: true, tmp, "1.0.16", _ => { }, CancellationToken.None);
        Assert(result.UsedSetup, "Expected setup installer to be selected");
        Assert(result.SourceUrl == rel.FallbackSetupUrl, $"Expected fallback URL, got {result.SourceUrl}");
        Assert(primaryHits == 1, $"404 must skip immediately without wasting retries (got {primaryHits})");
        Assert(fallbackHits == 1, $"Fallback must succeed on 1st attempt (got {fallbackHits})");
        Assert(File.Exists(result.PackagePath), "Downloaded package file must exist");
        Assert(new FileInfo(result.PackagePath).Length == goodSetup.Length, "Downloaded file size mismatch");
    }
    finally { Directory.Delete(tmp, true); }
});

// =========================================================================
// TEST 3: Both setup URLs 404 -> Cross-package failover to portableUrl
// =========================================================================
await RunTest("Both setup URLs 404 automatically fail over to portableUrl (.zip)", async () =>
{
    byte[] goodZip = MakeValidPayload(0x77);
    string zipSha = Sha256Hex(goodZip);

    var handler = new StubHttpHandler(req =>
    {
        string path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("PlanetDiscoverPortal-win64-portable.zip"))
            return BinaryResponse(req.Method, goodZip);
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    });

    using var http = new HttpClient(handler);
    var updater = new PortalSelfUpdater(http, "https://mock.gh", "https://mock.api", TimeSpan.Zero);
    var rel = new PortalReleaseInfo
    {
        Version = "1.0.17",
        SetupUrl = "https://mock.gh/o/r/releases/download/portal-v1.0.17/PlanetDiscoverPortalSetup.exe",
        FallbackSetupUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortalSetup.exe",
        PortableUrl = "https://mock.gh/o/r/releases/download/portal-v1.0.17/PlanetDiscoverPortal-win64-portable.zip",
        PortableSha256 = zipSha,
        PortableSize = goodZip.Length
    };

    string tmp = MakeTempDir("t3");
    try
    {
        var result = await updater.DownloadVerifiedPackageAsync(rel, preferSetup: true, tmp, "1.0.16", _ => { }, CancellationToken.None);
        Assert(!result.UsedSetup, "Expected portable zip fallback when both setup URLs are 404");
        Assert(result.PackagePath.EndsWith(".zip"), $"Expected .zip package, got {result.PackagePath}");
        Assert(result.SourceUrl == rel.PortableUrl, "Expected portable URL");
    }
    finally { Directory.Delete(tmp, true); }
});

// =========================================================================
// TEST 4: Corrupted SHA-256 on primary -> Auto-failover to healthy fallback
// =========================================================================
await RunTest("SHA-256 mismatch on primary fails over cleanly to verified fallback mirror", async () =>
{
    byte[] corruptSetup = MakeValidPayload(0x11);
    byte[] cleanSetup = MakeValidPayload(0x99);
    string expectedSha = Sha256Hex(cleanSetup);

    var handler = new StubHttpHandler(req =>
    {
        string path = req.RequestUri!.AbsolutePath;
        if (path.Contains("portal-v1.0.17")) return BinaryResponse(req.Method, corruptSetup);
        if (path.Contains("portal-latest")) return BinaryResponse(req.Method, cleanSetup);
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    });

    using var http = new HttpClient(handler);
    var updater = new PortalSelfUpdater(http, "https://mock.gh", "https://mock.api", TimeSpan.Zero);
    var rel = new PortalReleaseInfo
    {
        Version = "1.0.17",
        SetupUrl = "https://mock.gh/o/r/releases/download/portal-v1.0.17/PlanetDiscoverPortalSetup.exe",
        FallbackSetupUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortalSetup.exe",
        SetupSha256 = expectedSha,
        SetupSize = cleanSetup.Length
    };

    string tmp = MakeTempDir("t4");
    try
    {
        var result = await updater.DownloadVerifiedPackageAsync(rel, preferSetup: true, tmp, "1.0.16", _ => { }, CancellationToken.None);
        Assert(result.SourceUrl == rel.FallbackSetupUrl, "Must fail over to fallback after SHA mismatch on primary");
    }
    finally { Directory.Delete(tmp, true); }
});

// =========================================================================
// TEST 5: Transient HTTP 408 / 503 retries automatically and succeeds on 3rd try
// =========================================================================
await RunTest("Transient HTTP 408 & 503 automatically retry and succeed on attempt 3", async () =>
{
    byte[] payload = MakeValidPayload(0x55);
    string sha = Sha256Hex(payload);
    int attempts = 0;

    var handler = new StubHttpHandler(req =>
    {
        attempts++;
        if (attempts == 1) return new HttpResponseMessage(HttpStatusCode.RequestTimeout);
        if (attempts == 2) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        return BinaryResponse(req.Method, payload);
    });

    using var http = new HttpClient(handler);
    var updater = new PortalSelfUpdater(http, "https://mock.gh", "https://mock.api", TimeSpan.Zero);
    var rel = new PortalReleaseInfo
    {
        Version = "1.0.17",
        SetupUrl = "https://mock.gh/o/r/releases/download/portal-v1.0.17/PlanetDiscoverPortalSetup.exe",
        SetupSha256 = sha,
        SetupSize = payload.Length
    };

    string tmp = MakeTempDir("t5");
    try
    {
        var result = await updater.DownloadVerifiedPackageAsync(rel, preferSetup: true, tmp, "1.0.16", _ => { }, CancellationToken.None);
        Assert(attempts == 3, $"Expected 3 attempts, got {attempts}");
        Assert(File.Exists(result.PackagePath), "Package must exist after retry success");
    }
    finally { Directory.Delete(tmp, true); }
});

// =========================================================================
// TEST 6: Broken portal-latest (404 assets) auto-heals to newest healthy immutable portal-v*
// =========================================================================
await RunTest("Broken portal-latest (404 binaries) auto-heals via immutable portal-v* release discovery", async () =>
{
    byte[] v16Setup = MakeValidPayload(0xAB);
    string v16Sha = Sha256Hex(v16Setup);

    string brokenLatestManifest = JsonSerializer.Serialize(new
    {
        version = "1.0.17",
        setupUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortalSetup.exe",
        portableUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortal-win64-portable.zip",
        setupSize = 229000000L
    });

    string immutableV16Manifest = JsonSerializer.Serialize(new
    {
        version = "1.0.16",
        releaseTag = "portal-v1.0.16",
        setupUrl = "https://mock.gh/o/r/releases/download/portal-v1.0.16/PlanetDiscoverPortalSetup.exe",
        setupSha256 = v16Sha,
        setupSize = v16Setup.Length
    });

    string releasesApiList = JsonSerializer.Serialize(new object[]
    {
        new
        {
            tag_name = "portal-v1.0.18",
            name = "Portal Planet Discover v1.0.18",
            draft = true, // Rascunho incompleto DEVE ser ignorado!
            published_at = "2026-12-17T10:00:00Z",
            assets = new object[]
            {
                new { name = "PlanetDiscoverPortalSetup.exe", size = v16Setup.Length, browser_download_url = "https://mock.gh/o/r/releases/download/portal-v1.0.18/PlanetDiscoverPortalSetup.exe" }
            }
        },
        new
        {
            tag_name = "portal-v1.0.16",
            name = "Portal Planet Discover v1.0.16",
            draft = false,
            published_at = "2026-12-17T09:00:00Z",
            assets = new object[]
            {
                new { name = "PlanetDiscoverPortalSetup.exe", size = v16Setup.Length, browser_download_url = "https://mock.gh/o/r/releases/download/portal-v1.0.16/PlanetDiscoverPortalSetup.exe" },
                new { name = "portal-version.json", size = immutableV16Manifest.Length, browser_download_url = "https://mock.gh/o/r/releases/download/portal-v1.0.16/portal-version.json" }
            }
        }
    });

    var handler = new StubHttpHandler(req =>
    {
        string url = req.RequestUri!.ToString();
        if (url.Contains("/releases/download/portal-latest/portal-version.json"))
            return JsonResponse(brokenLatestManifest);
        if (url.Contains("/releases/download/portal-v1.0.16/portal-version.json"))
            return JsonResponse(immutableV16Manifest);
        if (url.Contains("/releases/download/portal-v1.0.16/PlanetDiscoverPortalSetup.exe"))
            return BinaryResponse(req.Method, v16Setup);
        if (url.Contains("/repos/o/r/releases?per_page=15"))
            return JsonResponse(releasesApiList);
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    });

    using var http = new HttpClient(handler);
    var updater = new PortalSelfUpdater(http, "https://mock.gh", "https://mock.api", TimeSpan.Zero);
    var catalog = new PortalCatalog { PortalRepo = "o/r", PortalReleaseTag = "portal-latest" };

    var discovered = await updater.CheckForUpdateAsync(catalog, "1.0.15", CancellationToken.None);
    Assert(discovered != null, "Expected auto-healing discovery of immutable portal-v1.0.16");
    Assert(discovered!.Version == "1.0.16", $"Expected v1.0.16 (skipping broken 1.0.17 and draft 1.0.18), got {discovered.Version}");
    Assert(discovered.SetupSha256 == v16Sha, "Expected SHA-256 enriched from immutable portal-version.json");
});

// =========================================================================
// TEST 7: All assets 404 or tiny invalid page -> CheckForUpdateAsync returns null
// =========================================================================
await RunTest("CheckForUpdateAsync returns null (never advertises 404 or tiny HTML error page)", async () =>
{
    string brokenManifest = JsonSerializer.Serialize(new
    {
        version = "1.0.16",
        setupUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortalSetup.exe",
        portableUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortal-win64-portable.zip"
    });

    var handler = new StubHttpHandler(req =>
    {
        string url = req.RequestUri!.ToString();
        if (url.Contains("/portal-version.json"))
            return JsonResponse(brokenManifest);
        if (url.Contains("/PlanetDiscoverPortalSetup.exe"))
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        if (url.Contains("/PlanetDiscoverPortal-win64-portable.zip"))
            return BinaryResponse(req.Method, Encoding.UTF8.GetBytes("<html>Not Found</html>")); // < 256 KB!
        if (url.Contains("/repos/o/r/releases?per_page=15"))
            return JsonResponse("[]");
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    });

    using var http = new HttpClient(handler);
    var updater = new PortalSelfUpdater(http, "https://mock.gh", "https://mock.api", TimeSpan.Zero);
    var catalog = new PortalCatalog { PortalRepo = "o/r", PortalReleaseTag = "portal-latest" };

    var discovered = await updater.CheckForUpdateAsync(catalog, "1.0.15", CancellationToken.None);
    Assert(discovered == null, "Must return null when no valid binary >= 256KB is reachable");
});

// =========================================================================
// TEST 8: Friendly localized error message when every mirror returns 404
// =========================================================================
await RunTest("Friendly localized error when all download mirrors return 404 (no raw HTTP jargon)", async () =>
{
    var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
    using var http = new HttpClient(handler);
    var updater = new PortalSelfUpdater(http, "https://mock.gh", "https://mock.api", TimeSpan.Zero);
    var rel = new PortalReleaseInfo
    {
        Version = "1.0.16",
        SetupUrl = "https://mock.gh/o/r/releases/download/portal-v1.0.16/PlanetDiscoverPortalSetup.exe",
        FallbackSetupUrl = "https://mock.gh/o/r/releases/download/portal-latest/PlanetDiscoverPortalSetup.exe"
    };

    string tmp = MakeTempDir("t8");
    try
    {
        bool threw = false;
        try
        {
            await updater.DownloadVerifiedPackageAsync(rel, preferSetup: true, tmp, "1.0.15", _ => { }, CancellationToken.None);
        }
        catch (InvalidOperationException ex)
        {
            threw = true;
            Assert(!ex.Message.Contains("Response status code does not indicate success"), $"Raw HttpClient error leaked: {ex.Message}");
            Assert(ex.Message.Contains("continuar jogando"), $"Expected friendly non-blocking message, got: {ex.Message}");
        }
        Assert(threw, "Expected exception when all mirrors return 404");
    }
    finally { Directory.Delete(tmp, true); }
});

// =========================================================================
// TEST 9: Static CI Workflow & Frontend Guardrails (Anti-Regression Lock)
// =========================================================================
await RunTest("CI build-portal.yml & app.js static anti-regression guardrails", () =>
{
    // Localiza a raiz do repositório subindo a partir de AppContext.BaseDirectory ou CurrentDirectory
    string? repoRoot = FindRepoRoot(Directory.GetCurrentDirectory()) ?? FindRepoRoot(AppContext.BaseDirectory);
    Assert(repoRoot != null, "Could not locate repository root containing .github/workflows/build-portal.yml");

    string wfPath = Path.Combine(repoRoot!, ".github", "workflows", "build-portal.yml");
    string wf = File.ReadAllText(wfPath);

    Assert(wf.Contains("concurrency:"), "build-portal.yml must declare concurrency lock");
    Assert(wf.Contains("cancel-in-progress: false"), "build-portal.yml concurrency must never cancel an in-flight release");
    Assert(wf.Contains("PortalSelfUpdaterTests.csproj"), "build-portal.yml must run PortalSelfUpdaterTests before publishing");
    Assert(wf.Contains("--draft"), "build-portal.yml must publish immutable release as --draft first");
    Assert(wf.Contains("--draft=false"), "build-portal.yml must undraft immutable release only after asset uploads");
    Assert(wf.Contains("Upload-ReleaseAssetWithRetry"), "build-portal.yml must retry asset uploads with size verification");
    Assert(wf.Contains("Assert-RemoteAssetHealthy"), "build-portal.yml must run post-publish HTTP smoke gate");

    int latestSetupIdx = wf.IndexOf("Upload-ReleaseAssetWithRetry -Tag $latestTag -FilePath $setupPath", StringComparison.Ordinal);
    int latestPortableIdx = wf.IndexOf("Upload-ReleaseAssetWithRetry -Tag $latestTag -FilePath $portablePath", StringComparison.Ordinal);
    int latestManifestIdx = wf.IndexOf("Upload-ReleaseAssetWithRetry -Tag $latestTag -FilePath $manifestPath", StringComparison.Ordinal);
    Assert(latestSetupIdx > 0 && latestPortableIdx > latestSetupIdx && latestManifestIdx > latestPortableIdx,
        "portal-latest MUST upload Setup.exe -> portable.zip -> portal-version.json STRICTLY LAST!");

    string appJsPath = Path.Combine(repoRoot!, "Portal", "src", "PlanetDiscoverPortal", "wwwroot", "app.js");
    string appJs = File.ReadAllText(appJsPath);
    Assert(!appJs.Contains("pState === 'error' ||"), "app.js portalNeedsUpdate must NEVER hijack Play button on Portal update error");
    Assert(appJs.Contains("post('dismissPortalUpdate')"), "app.js error banner must wire dismissPortalUpdate");
    Assert(appJs.Contains("st.isCheckingUpdate"), "app.js must surface in-flight update checking state instead of falsely showing 'Pronto para jogar'");
    Assert(appJs.Contains("st.updateCheckFailed"), "app.js must surface failed update check status instead of hiding errors behind 'Pronto para jogar'");
    Assert(appJs.Contains("pendingGameStates"), "app.js must buffer early gameState messages before initial snapshot");

    string catalogPath = Path.Combine(repoRoot!, "Portal", "catalog.json");
    string catalogText = File.ReadAllText(catalogPath);
    Assert(catalogText.Contains("game-win64-latest/manifest.v2.json"), "Portal/catalog.json must point directly to manifest.v2.json");

    return Task.CompletedTask;
});

string MakeGameManifestJson(string version, int buildNumber, string chunkSha, int compressedSize)
{
    var m = new DeltaManifest
    {
        SchemaVersion = 2,
        GameId = "planet-discover",
        Version = version,
        BuildNumber = buildNumber,
        ReleasedAt = "2026-12-19T02:00:00Z",
        Changelog = $"Release {version}",
        Executable = "StandaloneWindows64.exe",
        TotalFiles = 1,
        TotalBytes = 1024 * 1024,
        TotalCompressedBytes = compressedSize,
        Chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 262144, Avg = 1048576, Max = 4194304 },
        Packs = new List<PackInfo>
        {
            new() { Name = $"pack_{buildNumber}_1.bin", Url = $"https://mock.gh/o/r/releases/download/game-win64-v{buildNumber}/pack_{buildNumber}_1.bin", Size = compressedSize }
        },
        Files = new List<ManifestFile>
        {
            new()
            {
                Path = "StandaloneWindows64.exe",
                Size = 1024 * 1024,
                Sha256 = chunkSha,
                Chunks = new List<ManifestChunk>
                {
                    new() { Index = 0, Offset = 0, Size = 1024 * 1024, CompressedSize = compressedSize, Sha256 = chunkSha, Pack = 0, PackOffset = 0 }
                }
            }
        }
    };
    return JsonSerializer.Serialize(m);
}

string MakeCatalogJson(string manifestUrl) => JsonSerializer.Serialize(new PortalCatalog
{
    PortalRepo = "o/r",
    PortalReleaseTag = "portal-latest",
    Games = new List<GameCatalogEntry>
    {
        new()
        {
            Id = "planet-discover",
            Title = "Planets Discover",
            Status = "available",
            ManifestUrl = manifestUrl,
            ExecutableRelativePath = "StandaloneWindows64.exe",
            DefaultFolderName = "PlanetDiscover"
        }
    }
});

// =========================================================================
// TEST 10: PortalCoordinator detects game update v0.1.137 -> v0.1.140 with delta bytes
// =========================================================================
await RunTest("PortalCoordinator detects v0.1.137 -> v0.1.140 update with exact delta estimate", async () =>
{
    string tmpRoot = MakeTempDir("t10");
    try
    {
        string appDataDir = Path.Combine(tmpRoot, "appdata");
        string gameDir = Path.Combine(tmpRoot, "game");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, "StandaloneWindows64.exe"), "exe");
        File.WriteAllText(Path.Combine(gameDir, DeltaPatchEngine.InstalledManifestFileName),
            MakeGameManifestJson("0.1.137", 137, "sha_old_137", 100_000));

        string m140Json = MakeGameManifestJson("0.1.140", 140, "sha_new_140", 354_273_780);
        string catJson = MakeCatalogJson("https://mock.gh/o/r/releases/download/game-win64-latest/manifest.v2.json");

        var handler = new StubHttpHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.Contains("/catalog.json")) return JsonResponse(catJson);
            if (url.Contains("/game-win64-latest/manifest.v2.json")) return JsonResponse(m140Json);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var store = new PortalConfigStore(appDataDir);
        store.SetGameInstallDir("planet-discover", gameDir);
        using var coord = new PortalCoordinator(http, store, "https://mock.raw/catalog.json", "https://mock.api", TimeSpan.Zero, enableBackgroundPoll: false);

        await coord.InitializeAsync();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(coord.GetFullSnapshotPayload()));
        var st = doc.RootElement.GetProperty("states").GetProperty("planet-discover");
        Assert(st.GetProperty("state").GetString() == "update_available", $"Expected update_available, got {st.GetProperty("state").GetString()}");
        Assert(st.GetProperty("installedVersion").GetString() == "0.1.137", "Expected installedVersion 0.1.137");
        Assert(st.GetProperty("remoteVersion").GetString() == "0.1.140", "Expected remoteVersion 0.1.140");
        Assert(st.GetProperty("deltaDownloadBytes").GetInt64() == 354_273_780, "Expected exact delta bytes");
        Assert(!st.GetProperty("isCheckingUpdate").GetBoolean(), "isCheckingUpdate must be false after check completes");
        Assert(!st.GetProperty("updateCheckFailed").GetBoolean(), "updateCheckFailed must be false on success");
    }
    finally { Directory.Delete(tmpRoot, true); }
});

// =========================================================================
// TEST 11: Transient HTTP 503/502 on manifest.v2.json retries and succeeds on 3rd attempt
// =========================================================================
await RunTest("PortalCoordinator retries transient 503 & 502 on manifest.v2.json and succeeds on attempt 3", async () =>
{
    string tmpRoot = MakeTempDir("t11");
    try
    {
        string appDataDir = Path.Combine(tmpRoot, "appdata");
        string gameDir = Path.Combine(tmpRoot, "game");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, "StandaloneWindows64.exe"), "exe");
        File.WriteAllText(Path.Combine(gameDir, DeltaPatchEngine.InstalledManifestFileName),
            MakeGameManifestJson("0.1.137", 137, "sha_old_137", 100_000));

        string m140Json = MakeGameManifestJson("0.1.140", 140, "sha_new_140", 250_000);
        string catJson = MakeCatalogJson("https://mock.gh/o/r/releases/download/game-win64-latest/manifest.v2.json");
        int manifestHits = 0;

        var handler = new StubHttpHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.Contains("/catalog.json")) return JsonResponse(catJson);
            if (url.Contains("/game-win64-latest/manifest.v2.json"))
            {
                manifestHits++;
                if (manifestHits == 1) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                if (manifestHits == 2) return new HttpResponseMessage(HttpStatusCode.BadGateway);
                return JsonResponse(m140Json);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var store = new PortalConfigStore(appDataDir);
        store.SetGameInstallDir("planet-discover", gameDir);
        using var coord = new PortalCoordinator(http, store, "https://mock.raw/catalog.json", "https://mock.api", TimeSpan.Zero, enableBackgroundPoll: false);

        await coord.InitializeAsync();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(coord.GetFullSnapshotPayload()));
        var st = doc.RootElement.GetProperty("states").GetProperty("planet-discover");
        Assert(manifestHits == 3, $"Expected 3 attempts, got {manifestHits}");
        Assert(st.GetProperty("state").GetString() == "update_available", "Expected update_available after retry recovery");
        Assert(st.GetProperty("remoteVersion").GetString() == "0.1.140", "Expected remoteVersion 0.1.140");
    }
    finally { Directory.Delete(tmpRoot, true); }
});

// =========================================================================
// TEST 12: Broken game-win64-latest (404) auto-heals via GitHub Releases API (game-win64-v140)
// =========================================================================
await RunTest("PortalCoordinator auto-heals 404 game-win64-latest via immutable game-win64-v* API discovery", async () =>
{
    string tmpRoot = MakeTempDir("t12");
    try
    {
        string appDataDir = Path.Combine(tmpRoot, "appdata");
        string gameDir = Path.Combine(tmpRoot, "game");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, "StandaloneWindows64.exe"), "exe");
        File.WriteAllText(Path.Combine(gameDir, DeltaPatchEngine.InstalledManifestFileName),
            MakeGameManifestJson("0.1.137", 137, "sha_old_137", 100_000));

        string m140Json = MakeGameManifestJson("0.1.140", 140, "sha_new_140", 300_000);
        string catJson = MakeCatalogJson("https://mock.gh/o/r/releases/download/game-win64-latest/manifest.v2.json");
        string releasesApi = JsonSerializer.Serialize(new object[]
        {
            new
            {
                tag_name = "game-win64-v141",
                draft = true, // Draft MUST be ignored
                assets = new object[] { new { name = "manifest.v2.json", browser_download_url = "https://mock.gh/o/r/releases/download/game-win64-v141/manifest.v2.json" } }
            },
            new
            {
                tag_name = "game-win64-v140",
                draft = false,
                assets = new object[] { new { name = "manifest.v2.json", browser_download_url = "https://mock.gh/o/r/releases/download/game-win64-v140/manifest.v2.json" } }
            },
            new
            {
                tag_name = "game-win64-v137",
                draft = false,
                assets = new object[] { new { name = "manifest.v2.json", browser_download_url = "https://mock.gh/o/r/releases/download/game-win64-v137/manifest.v2.json" } }
            }
        });

        var handler = new StubHttpHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.Contains("/catalog.json")) return JsonResponse(catJson);
            if (url.Contains("/repos/o/r/releases?per_page=15")) return JsonResponse(releasesApi);
            if (url.Contains("/game-win64-v140/manifest.v2.json")) return JsonResponse(m140Json);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var store = new PortalConfigStore(appDataDir);
        store.SetGameInstallDir("planet-discover", gameDir);
        using var coord = new PortalCoordinator(http, store, "https://mock.raw/catalog.json", "https://mock.api", TimeSpan.Zero, enableBackgroundPoll: false);

        await coord.InitializeAsync();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(coord.GetFullSnapshotPayload()));
        var st = doc.RootElement.GetProperty("states").GetProperty("planet-discover");
        Assert(st.GetProperty("state").GetString() == "update_available", "Expected update_available via API auto-heal");
        Assert(st.GetProperty("remoteVersion").GetString() == "0.1.140", "Expected healed remoteVersion 0.1.140");
    }
    finally { Directory.Delete(tmpRoot, true); }
});

// =========================================================================
// TEST 13: Offline / total manifest failure sets UpdateCheckFailed=true while keeping game playable
// =========================================================================
await RunTest("Total manifest fetch failure sets UpdateCheckFailed=true without blocking offline Play", async () =>
{
    string tmpRoot = MakeTempDir("t13");
    try
    {
        string appDataDir = Path.Combine(tmpRoot, "appdata");
        string gameDir = Path.Combine(tmpRoot, "game");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(gameDir, "StandaloneWindows64.exe"), "exe");
        File.WriteAllText(Path.Combine(gameDir, DeltaPatchEngine.InstalledManifestFileName),
            MakeGameManifestJson("0.1.137", 137, "sha_old_137", 100_000));

        string catJson = MakeCatalogJson("https://mock.gh/o/r/releases/download/game-win64-latest/manifest.v2.json");

        var handler = new StubHttpHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.Contains("/catalog.json")) return JsonResponse(catJson);
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        using var http = new HttpClient(handler);
        var store = new PortalConfigStore(appDataDir);
        store.SetGameInstallDir("planet-discover", gameDir);
        using var coord = new PortalCoordinator(http, store, "https://mock.raw/catalog.json", "https://mock.api", TimeSpan.Zero, enableBackgroundPoll: false);

        await coord.InitializeAsync();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(coord.GetFullSnapshotPayload()));
        var st = doc.RootElement.GetProperty("states").GetProperty("planet-discover");
        Assert(st.GetProperty("state").GetString() == "ready", "Installed game must stay playable offline");
        Assert(!st.GetProperty("isCheckingUpdate").GetBoolean(), "isCheckingUpdate must be false when done");
        Assert(st.GetProperty("updateCheckFailed").GetBoolean(), "updateCheckFailed MUST be true so UI warns user instead of silently saying 'Pronto para jogar'");
    }
    finally { Directory.Delete(tmpRoot, true); }
});

byte[] GzipCompress(byte[] raw)
{
    using var ms = new MemoryStream();
    using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
        gz.Write(raw, 0, raw.Length);
    return ms.ToArray();
}

byte[] MakePseudoRandomBytes(uint seed, int sizeBytes)
{
    var data = new byte[sizeBytes];
    uint x = seed == 0 ? 0x9E3779B9u : seed;
    for (int i = 0; i < data.Length; i++)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        data[i] = (byte)(x & 0xFF);
    }
    return data;
}

HttpResponseMessage RangeBinaryResponse(HttpRequestMessage req, byte[] packBytes, Action<long, long>? onRangeHit = null)
{
    var range = req.Headers.Range?.Ranges.FirstOrDefault();
    if (range != null && range.From.HasValue)
    {
        long start = range.From.Value;
        long end = range.To.HasValue ? Math.Min(range.To.Value, packBytes.Length - 1) : packBytes.Length - 1;
        if (start < 0 || start >= packBytes.Length || end < start)
            return new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable);

        onRangeHit?.Invoke(start, end);
        int len = (int)(end - start + 1);
        var slice = new byte[len];
        Buffer.BlockCopy(packBytes, (int)start, slice, 0, len);
        var resp = new HttpResponseMessage(HttpStatusCode.PartialContent)
        {
            Content = new ByteArrayContent(slice)
        };
        resp.Content.Headers.ContentLength = len;
        resp.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, packBytes.Length);
        return resp;
    }
    return BinaryResponse(req.Method, packBytes);
}

// =========================================================================
// TEST 14: Corrupt staged .bin (same size, wrong bytes) self-heals via SHA-256
// =========================================================================
await RunTest("Corrupt staged .bin (same size, wrong bytes) self-heals via SHA-256 verification without LocalDataMismatchException", async () =>
{
    string installDir = MakeTempDir("t14");
    try
    {
        byte[] chunk0 = MakePseudoRandomBytes(0x1401, 300 * 1024);
        byte[] chunk1 = MakePseudoRandomBytes(0x1402, 300 * 1024);
        byte[] fullFile = new byte[chunk0.Length + chunk1.Length];
        Buffer.BlockCopy(chunk0, 0, fullFile, 0, chunk0.Length);
        Buffer.BlockCopy(chunk1, 0, fullFile, chunk0.Length, chunk1.Length);

        string sha0 = Sha256Hex(chunk0);
        string sha1 = Sha256Hex(chunk1);
        string fullSha = Sha256Hex(fullFile);

        byte[] gz0 = GzipCompress(chunk0);
        byte[] gz1 = GzipCompress(chunk1);
        byte[] packBytes = new byte[gz0.Length + gz1.Length];
        Buffer.BlockCopy(gz0, 0, packBytes, 0, gz0.Length);
        Buffer.BlockCopy(gz1, 0, packBytes, gz0.Length, gz1.Length);

        var remote = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.200",
            BuildNumber = 200,
            Executable = "data.bin",
            TotalFiles = 1,
            TotalBytes = fullFile.Length,
            TotalCompressedBytes = packBytes.Length,
            Chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 262144, Avg = 1048576, Max = 4194304 },
            Packs = new List<PackInfo>
            {
                new() { Name = "pack_200_1.bin", Url = "https://mock.gh/o/r/releases/download/game-win64-v200/pack_200_1.bin", Size = packBytes.Length }
            },
            Files = new List<ManifestFile>
            {
                new()
                {
                    Path = "data.bin",
                    Size = fullFile.Length,
                    Sha256 = fullSha,
                    Chunks = new List<ManifestChunk>
                    {
                        new() { Index = 0, Offset = 0, Size = chunk0.Length, CompressedSize = gz0.Length, Sha256 = sha0, Pack = 0, PackOffset = 0 },
                        new() { Index = 1, Offset = chunk0.Length, Size = chunk1.Length, CompressedSize = gz1.Length, Sha256 = sha1, Pack = 0, PackOffset = gz0.Length }
                    }
                }
            }
        };

        // Pre-seed staging with corrupt chunk0 (exact same size, 1 flipped byte) and valid chunk1
        string stagingDir = Path.Combine(installDir, DeltaPatchEngine.StagingDirName);
        Directory.CreateDirectory(stagingDir);
        byte[] corruptChunk0 = (byte[])chunk0.Clone();
        corruptChunk0[1234] ^= 0xFF;
        await File.WriteAllBytesAsync(Path.Combine(stagingDir, $"{sha0}.bin"), corruptChunk0);
        await File.WriteAllBytesAsync(Path.Combine(stagingDir, $"{sha1}.bin"), chunk1);

        int rangeRequests = 0;
        var handler = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.ToString().Contains("pack_200_1.bin"))
                return RangeBinaryResponse(req, packBytes, (_, _) => Interlocked.Increment(ref rangeRequests));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var engine = new DeltaPatchEngine(http);
        var plan = await engine.AnalyzeDeltaAsync(installDir, remote, forceFullHashCheck: false, progress: null, CancellationToken.None);
        await engine.ApplyDeltaUpdateAsync(installDir, remote, plan, (_, _, _, _, _, _) => { }, CancellationToken.None);

        Assert(rangeRequests >= 1, $"Expected corrupt staged .bin to trigger re-download via HTTP Range, got {rangeRequests}");
        string installedPath = Path.Combine(installDir, "data.bin");
        Assert(File.Exists(installedPath), "Installed data.bin must exist");
        string actualSha = Sha256Hex(await File.ReadAllBytesAsync(installedPath));
        Assert(actualSha == fullSha, $"Final SHA-256 mismatch: expected {fullSha}, got {actualSha}");
    }
    finally { Directory.Delete(installDir, true); }
});

// =========================================================================
// TEST 15: Corrupt local reused chunk self-heals in-place during ApplyDeltaUpdateAsync
// =========================================================================
await RunTest("Corrupt local reused chunk self-heals in-place during ApplyDeltaUpdateAsync without full-disk rescan", async () =>
{
    string installDir = MakeTempDir("t15");
    try
    {
        byte[] chunk0 = MakePseudoRandomBytes(0x1501, 300 * 1024);
        byte[] chunk1V1 = MakePseudoRandomBytes(0x1502, 300 * 1024);
        byte[] chunk1V2 = MakePseudoRandomBytes(0x1503, 300 * 1024);

        byte[] v1Bytes = new byte[chunk0.Length + chunk1V1.Length];
        Buffer.BlockCopy(chunk0, 0, v1Bytes, 0, chunk0.Length);
        Buffer.BlockCopy(chunk1V1, 0, v1Bytes, chunk0.Length, chunk1V1.Length);

        byte[] v2Bytes = new byte[chunk0.Length + chunk1V2.Length];
        Buffer.BlockCopy(chunk0, 0, v2Bytes, 0, chunk0.Length);
        Buffer.BlockCopy(chunk1V2, 0, v2Bytes, chunk0.Length, chunk1V2.Length);

        string sha0 = Sha256Hex(chunk0);
        string sha1V1 = Sha256Hex(chunk1V1);
        string sha1V2 = Sha256Hex(chunk1V2);
        string v1Sha = Sha256Hex(v1Bytes);
        string v2Sha = Sha256Hex(v2Bytes);

        string localPath = Path.Combine(installDir, "data.bin");
        await File.WriteAllBytesAsync(localPath, v1Bytes);
        DateTime originalMtime = File.GetLastWriteTimeUtc(localPath);
        File.SetLastWriteTimeUtc(localPath, originalMtime);
        originalMtime = File.GetLastWriteTimeUtc(localPath);

        var installedV1 = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.200",
            BuildNumber = 200,
            Executable = "data.bin",
            TotalFiles = 1,
            TotalBytes = v1Bytes.Length,
            Chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 262144, Avg = 1048576, Max = 4194304 },
            Files = new List<ManifestFile>
            {
                new()
                {
                    Path = "data.bin",
                    Size = v1Bytes.Length,
                    Sha256 = v1Sha,
                    Chunks = new List<ManifestChunk>
                    {
                        new() { Index = 0, Offset = 0, Size = chunk0.Length, CompressedSize = 1000, Sha256 = sha0, Pack = 0, PackOffset = 0 },
                        new() { Index = 1, Offset = chunk0.Length, Size = chunk1V1.Length, CompressedSize = 1000, Sha256 = sha1V1, Pack = 0, PackOffset = 1000 }
                    }
                }
            },
            LocalState = new Dictionary<string, LocalFileState>(StringComparer.OrdinalIgnoreCase)
            {
                ["data.bin"] = new() { Size = v1Bytes.Length, MtimeTicks = originalMtime.Ticks }
            }
        };
        await File.WriteAllTextAsync(
            Path.Combine(installDir, DeltaPatchEngine.InstalledManifestFileName),
            JsonSerializer.Serialize(installedV1));

        // Corrupt 1 byte inside chunk0 while restoring the EXACT original LastWriteTimeUtc
        byte[] corruptedV1 = (byte[])v1Bytes.Clone();
        corruptedV1[2048] ^= 0xFF;
        await File.WriteAllBytesAsync(localPath, corruptedV1);
        File.SetLastWriteTimeUtc(localPath, originalMtime);
        Assert(new FileInfo(localPath).LastWriteTimeUtc.Ticks == originalMtime.Ticks, "Precondition: mtime ticks must match LocalState");

        byte[] gz0 = GzipCompress(chunk0);
        byte[] gz1V2 = GzipCompress(chunk1V2);
        byte[] packV2 = new byte[gz0.Length + gz1V2.Length];
        Buffer.BlockCopy(gz0, 0, packV2, 0, gz0.Length);
        Buffer.BlockCopy(gz1V2, 0, packV2, gz0.Length, gz1V2.Length);

        var remoteV2 = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.201",
            BuildNumber = 201,
            Executable = "data.bin",
            TotalFiles = 1,
            TotalBytes = v2Bytes.Length,
            TotalCompressedBytes = packV2.Length,
            Chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 262144, Avg = 1048576, Max = 4194304 },
            Packs = new List<PackInfo>
            {
                new() { Name = "pack_201_1.bin", Url = "https://mock.gh/o/r/releases/download/game-win64-v201/pack_201_1.bin", Size = packV2.Length }
            },
            Files = new List<ManifestFile>
            {
                new()
                {
                    Path = "data.bin",
                    Size = v2Bytes.Length,
                    Sha256 = v2Sha,
                    Chunks = new List<ManifestChunk>
                    {
                        new() { Index = 0, Offset = 0, Size = chunk0.Length, CompressedSize = gz0.Length, Sha256 = sha0, Pack = 0, PackOffset = 0 },
                        new() { Index = 1, Offset = chunk0.Length, Size = chunk1V2.Length, CompressedSize = gz1V2.Length, Sha256 = sha1V2, Pack = 0, PackOffset = gz0.Length }
                    }
                }
            }
        };

        bool chunk0Redownloaded = false;
        int rangeRequests = 0;
        var handler = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.ToString().Contains("pack_201_1.bin"))
                return RangeBinaryResponse(req, packV2, (start, end) =>
                {
                    Interlocked.Increment(ref rangeRequests);
                    if (start <= 0 && end >= gz0.Length - 1)
                        Volatile.Write(ref chunk0Redownloaded, true);
                });
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var engine = new DeltaPatchEngine(http);

        var plan = await engine.AnalyzeDeltaAsync(installDir, remoteV2, forceFullHashCheck: false, progress: null, CancellationToken.None);
        Assert(plan.LocalIndex.ContainsKey(sha0), "Precondition: chunk0 must be trusted in plan.LocalIndex when mtime matches");

        await engine.ApplyDeltaUpdateAsync(installDir, remoteV2, plan, (_, _, _, _, _, _) => { }, CancellationToken.None);

        Assert(chunk0Redownloaded, "ApplyDeltaUpdateAsync must detect corrupt reused chunk0 and re-download it from mock pack");
        Assert(rangeRequests >= 2, $"Expected at least 2 range requests (chunk1_v2 + healed chunk0), got {rangeRequests}");
        string actualSha = Sha256Hex(await File.ReadAllBytesAsync(localPath));
        Assert(actualSha == v2Sha, $"Final v2 SHA-256 mismatch: expected {v2Sha}, got {actualSha}");
    }
    finally { Directory.Delete(installDir, true); }
});

// =========================================================================
// TEST 16: AnalyzeDeltaAsync smooth byte-weighted 0..100% progress + fast-path
// =========================================================================
await RunTest("AnalyzeDeltaAsync reports smooth byte-weighted 0..100% progress and fast-paths intact multi-chunk files on forceFullHashCheck", async () =>
{
    string installDir = MakeTempDir("t16");
    try
    {
        var chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 128 * 1024, Avg = 256 * 1024, Max = 512 * 1024 };
        var files = new List<ManifestFile>();
        long totalBytes = 0;

        for (int i = 1; i <= 14; i++)
        {
            int size = (i == 14) ? (2 * 1024 * 1024) : (600 * 1024);
            string relPath = $"file_{i:00}.dat";
            string fullPath = Path.Combine(installDir, relPath);
            byte[] data = MakePseudoRandomBytes((uint)(0x1600 + i), size);
            await File.WriteAllBytesAsync(fullPath, data);

            var scanned = await GearChunker.ScanFileAsync(fullPath, chunking, CancellationToken.None);
            Assert(scanned.Count >= 2, $"Expected {relPath} to be multi-chunk, got {scanned.Count}");

            files.Add(new ManifestFile
            {
                Path = relPath,
                Size = data.Length,
                Sha256 = Sha256Hex(data),
                Chunks = scanned.Select((sc, idx) => new ManifestChunk
                {
                    Index = idx,
                    Offset = sc.Offset,
                    Size = sc.Size,
                    CompressedSize = sc.Size,
                    Sha256 = sc.Sha256,
                    Pack = 0,
                    PackOffset = 0
                }).ToList()
            });
            totalBytes += data.Length;
        }

        var remote = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.202",
            BuildNumber = 202,
            Executable = "file_01.dat",
            TotalFiles = files.Count,
            TotalBytes = totalBytes,
            Chunking = chunking,
            Files = files
        };

        var reports = new List<(double pct, string status)>();
        var progress = new DirectTestProgress<(double percent, string status)>(p =>
        {
            lock (reports) reports.Add(p);
        });

        using var http = new HttpClient(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));
        var engine = new DeltaPatchEngine(http);
        var plan = await engine.AnalyzeDeltaAsync(installDir, remote, forceFullHashCheck: true, progress, CancellationToken.None);

        Assert(plan.FilesUpToDate == 14, $"Expected FilesUpToDate == 14, got {plan.FilesUpToDate}");
        Assert(plan.FilesToPatch == 0, $"Expected FilesToPatch == 0, got {plan.FilesToPatch}");
        Assert(reports.Count >= 3, $"Expected multiple progress reports, got {reports.Count}");

        double prev = -1;
        bool hasMidRange = false;
        foreach (var (pct, _) in reports)
        {
            Assert(pct >= prev - 0.001, $"Progress must be monotonically non-decreasing: {pct} < {prev}");
            prev = pct;
            if (pct > 15.0 && pct < 95.0)
                hasMidRange = true;
        }

        Assert(hasMidRange, $"Expected at least one progress report strictly between 15% and 95% (got [{string.Join(", ", reports.Select(r => r.pct.ToString("0.0")))}])");
        Assert(Math.Abs(reports[^1].pct - 100.0) < 0.001, $"Expected final progress report to be 100%, got {reports[^1].pct}");

        var firstFile14 = reports.FirstOrDefault(r => r.status.Contains("file_14", StringComparison.OrdinalIgnoreCase));
        Assert(!string.IsNullOrEmpty(firstFile14.status), "Expected progress status reporting file_14.dat");
        Assert(firstFile14.pct < 82.0, $"Expected byte-weighted progress at file_14 start to be < 82% (2 MB tail weight), got {firstFile14.pct:0.0}%");
    }
    finally { Directory.Delete(installDir, true); }
});

// =========================================================================
// TEST 17: PortalCoordinator verifying progress > 10% and off SynchronizationContext
// =========================================================================
await RunTest("PortalCoordinator InstallOrUpdateGameAsync reports verifying progress > 10% and runs heavy work off SynchronizationContext", async () =>
{
    string tmpRoot = MakeTempDir("t17");
    var prevSyncCtx = SynchronizationContext.Current;
    var countingCtx = new CountingSyncContext();
    try
    {
        string appDataDir = Path.Combine(tmpRoot, "appdata");
        string gameDir = Path.Combine(tmpRoot, "game");
        Directory.CreateDirectory(gameDir);

        var chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 128 * 1024, Avg = 256 * 1024, Max = 512 * 1024 };
        byte[] exeBytes = MakePseudoRandomBytes(0x1701, 600 * 1024);
        byte[] dataBytes = MakePseudoRandomBytes(0x1702, 600 * 1024);
        string exePath = Path.Combine(gameDir, "TestGameMock.exe");
        string dataPath = Path.Combine(gameDir, "assets.dat");
        await File.WriteAllBytesAsync(exePath, exeBytes);
        await File.WriteAllBytesAsync(dataPath, dataBytes);

        var exeChunks = await GearChunker.ScanFileAsync(exePath, chunking, CancellationToken.None);
        var dataChunks = await GearChunker.ScanFileAsync(dataPath, chunking, CancellationToken.None);

        var manifest = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.203",
            BuildNumber = 203,
            Executable = "TestGameMock.exe",
            TotalFiles = 2,
            TotalBytes = exeBytes.Length + dataBytes.Length,
            Chunking = chunking,
            Files = new List<ManifestFile>
            {
                new()
                {
                    Path = "TestGameMock.exe",
                    Size = exeBytes.Length,
                    Sha256 = Sha256Hex(exeBytes),
                    Chunks = exeChunks.Select((sc, idx) => new ManifestChunk { Index = idx, Offset = sc.Offset, Size = sc.Size, CompressedSize = sc.Size, Sha256 = sc.Sha256, Pack = 0, PackOffset = 0 }).ToList()
                },
                new()
                {
                    Path = "assets.dat",
                    Size = dataBytes.Length,
                    Sha256 = Sha256Hex(dataBytes),
                    Chunks = dataChunks.Select((sc, idx) => new ManifestChunk { Index = idx, Offset = sc.Offset, Size = sc.Size, CompressedSize = sc.Size, Sha256 = sc.Sha256, Pack = 0, PackOffset = 0 }).ToList()
                }
            }
        };
        string manifestJson = JsonSerializer.Serialize(manifest);
        await File.WriteAllTextAsync(Path.Combine(gameDir, DeltaPatchEngine.InstalledManifestFileName), manifestJson);

        string catJson = JsonSerializer.Serialize(new PortalCatalog
        {
            PortalRepo = "o/r",
            PortalReleaseTag = "portal-latest",
            Games = new List<GameCatalogEntry>
            {
                new()
                {
                    Id = "planet-discover",
                    Title = "Planets Discover",
                    Status = "available",
                    ManifestUrl = "https://mock.gh/o/r/releases/download/game-win64-latest/manifest.v2.json",
                    ExecutableRelativePath = "TestGameMock.exe",
                    DefaultFolderName = "PlanetDiscover"
                }
            }
        });

        var handler = new StubHttpHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.Contains("/catalog.json")) return JsonResponse(catJson);
            if (url.Contains("/manifest.v2.json")) return JsonResponse(manifestJson);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var store = new PortalConfigStore(appDataDir);
        store.SetGameInstallDir("planet-discover", gameDir);
        using var coord = new PortalCoordinator(http, store, "https://mock.raw/catalog.json", "https://mock.api", TimeSpan.Zero, enableBackgroundPoll: false);
        await coord.InitializeAsync();

        var verifyingEvents = new List<(double pct, string status)>();
        bool trackSyncPosts = false;
        int syncPostsDuringVerifying = 0;

        coord.OnEventToUi += (evt, payload) =>
        {
            if (evt == "gameState" && payload is GameStateSnapshot gs)
            {
                if (gs.State == "verifying")
                {
                    Volatile.Write(ref trackSyncPosts, true);
                    lock (verifyingEvents) verifyingEvents.Add((gs.ProgressPercent, gs.StatusText));
                }
                else
                {
                    Volatile.Write(ref trackSyncPosts, false);
                }
            }
        };

        countingCtx.OnDispatch = () =>
        {
            if (Volatile.Read(ref trackSyncPosts))
                Interlocked.Increment(ref syncPostsDuringVerifying);
        };

        SynchronizationContext.SetSynchronizationContext(countingCtx);
        await coord.InstallOrUpdateGameAsync("planet-discover", forceRepair: true);

        Assert(verifyingEvents.Any(e => e.pct > 15.0),
            $"Expected at least one verifying gameState event with progressPercent > 15 (got [{string.Join(", ", verifyingEvents.Select(e => e.pct.ToString("0.0")))}])");
        Assert(syncPostsDuringVerifying == 0,
            $"Heavy verifying scan callbacks must NOT post to SynchronizationContext (got {syncPostsDuringVerifying})");
    }
    finally
    {
        SynchronizationContext.SetSynchronizationContext(prevSyncCtx);
        Directory.Delete(tmpRoot, true);
    }
});

// =========================================================================
// TEST 18: app.js static guardrail for verifying status/cancel and CONTINUAR
// =========================================================================
await RunTest("app.js static guardrail: verifying shows st.statusText + cancelBtn, and never renders CONTINUAR (—)", () =>
{
    string? repoRoot = FindRepoRoot(Directory.GetCurrentDirectory()) ?? FindRepoRoot(AppContext.BaseDirectory);
    Assert(repoRoot != null, "Could not locate repository root");

    string appJsPath = Path.Combine(repoRoot!, "Portal", "src", "PlanetDiscoverPortal", "wwwroot", "app.js");
    string appJs = File.ReadAllText(appJsPath);

    int verifyingStart = appJs.IndexOf("else if (st.state === 'verifying')", StringComparison.Ordinal);
    int downloadingStart = appJs.IndexOf("else if (st.state === 'downloading')", verifyingStart >= 0 ? verifyingStart : 0, StringComparison.Ordinal);
    Assert(verifyingStart > 0 && downloadingStart > verifyingStart, "Could not locate verifying branch in app.js");
    string verifyingBranch = appJs[verifyingStart..downloadingStart];
    Assert(verifyingBranch.Contains("st.statusText ||", StringComparison.Ordinal),
        "verifying branch in app.js must display live st.statusText || fallback");
    Assert(verifyingBranch.Contains("cancelBtn.classList.remove('hidden')", StringComparison.Ordinal),
        "verifying branch in app.js must unhide cancelBtn");
    Assert(verifyingBranch.Contains("post('cancel'", StringComparison.Ordinal),
        "verifying branch in app.js must wire cancelBtn to post('cancel', ...)");

    int updateStart = appJs.IndexOf("else if (st.state === 'update_available')", downloadingStart, StringComparison.Ordinal);
    int fallbackStart = appJs.IndexOf("} else {", updateStart >= 0 ? updateStart : 0, StringComparison.Ordinal);
    int errBlockStart = appJs.IndexOf("if (st.errorMessage)", fallbackStart >= 0 ? fallbackStart : 0, StringComparison.Ordinal);
    Assert(updateStart > 0 && fallbackStart > updateStart && errBlockStart > fallbackStart,
        "Could not locate update_available and fallback branches in app.js");

    string updateBranch = appJs[updateStart..fallbackStart];
    string fallbackBranch = appJs[fallbackStart..errBlockStart];

    Assert(updateBranch.Contains("remaining > 0", StringComparison.Ordinal) &&
           updateBranch.IndexOf("remaining > 0", StringComparison.Ordinal) < updateBranch.IndexOf("CONTINUAR (${fmtBytes(remaining)})", StringComparison.Ordinal),
        "update_available branch must guard remaining > 0 before rendering CONTINUAR (${fmtBytes(remaining)})");
    Assert(fallbackBranch.Contains("remaining > 0", StringComparison.Ordinal) &&
           fallbackBranch.IndexOf("remaining > 0", StringComparison.Ordinal) < fallbackBranch.IndexOf("CONTINUAR (${fmtBytes(remaining)})", StringComparison.Ordinal),
        "fallback branch must guard remaining > 0 before rendering CONTINUAR (${fmtBytes(remaining)})");

    return Task.CompletedTask;
});

// =========================================================================
// TEST 19: Surgical local chunk invalidation re-downloads ONLY corrupt chunk(s)
// =========================================================================
await RunTest("Surgical local chunk invalidation re-downloads ONLY corrupt chunk(s) and preserves healthy local chunks", async () =>
{
    string installDir = MakeTempDir("t19");
    try
    {
        byte[] ch0 = MakePseudoRandomBytes(0x1901, 300 * 1024);
        byte[] ch1 = MakePseudoRandomBytes(0x1902, 300 * 1024);
        byte[] ch2 = MakePseudoRandomBytes(0x1903, 300 * 1024);
        byte[] ch3 = MakePseudoRandomBytes(0x1904, 16 * 1024);

        byte[] v1Bytes = new byte[ch0.Length + ch1.Length + ch2.Length];
        Buffer.BlockCopy(ch0, 0, v1Bytes, 0, ch0.Length);
        Buffer.BlockCopy(ch1, 0, v1Bytes, ch0.Length, ch1.Length);
        Buffer.BlockCopy(ch2, 0, v1Bytes, ch0.Length + ch1.Length, ch2.Length);

        byte[] v2Bytes = new byte[v1Bytes.Length + ch3.Length];
        Buffer.BlockCopy(v1Bytes, 0, v2Bytes, 0, v1Bytes.Length);
        Buffer.BlockCopy(ch3, 0, v2Bytes, v1Bytes.Length, ch3.Length);

        string sha0 = Sha256Hex(ch0);
        string sha1 = Sha256Hex(ch1);
        string sha2 = Sha256Hex(ch2);
        string sha3 = Sha256Hex(ch3);
        string v1Sha = Sha256Hex(v1Bytes);
        string v2Sha = Sha256Hex(v2Bytes);

        string localPath = Path.Combine(installDir, "data.bin");
        await File.WriteAllBytesAsync(localPath, v1Bytes);
        DateTime originalMtime = File.GetLastWriteTimeUtc(localPath);
        File.SetLastWriteTimeUtc(localPath, originalMtime);
        originalMtime = File.GetLastWriteTimeUtc(localPath);

        var installedV1 = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.203",
            BuildNumber = 203,
            Executable = "data.bin",
            TotalFiles = 1,
            TotalBytes = v1Bytes.Length,
            Chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 262144, Avg = 1048576, Max = 4194304 },
            Files = new List<ManifestFile>
            {
                new()
                {
                    Path = "data.bin",
                    Size = v1Bytes.Length,
                    Sha256 = v1Sha,
                    Chunks = new List<ManifestChunk>
                    {
                        new() { Index = 0, Offset = 0, Size = ch0.Length, CompressedSize = 1000, Sha256 = sha0, Pack = 0, PackOffset = 0 },
                        new() { Index = 1, Offset = ch0.Length, Size = ch1.Length, CompressedSize = 1000, Sha256 = sha1, Pack = 0, PackOffset = 1000 },
                        new() { Index = 2, Offset = ch0.Length + ch1.Length, Size = ch2.Length, CompressedSize = 1000, Sha256 = sha2, Pack = 0, PackOffset = 2000 }
                    }
                }
            },
            LocalState = new Dictionary<string, LocalFileState>(StringComparer.OrdinalIgnoreCase)
            {
                ["data.bin"] = new() { Size = v1Bytes.Length, MtimeTicks = originalMtime.Ticks }
            }
        };
        await File.WriteAllTextAsync(
            Path.Combine(installDir, DeltaPatchEngine.InstalledManifestFileName),
            JsonSerializer.Serialize(installedV1));

        // Corrupt 1 byte inside ch1 ONLY while preserving exact LastWriteTimeUtc
        byte[] corruptedV1 = (byte[])v1Bytes.Clone();
        corruptedV1[ch0.Length + 2048] ^= 0xFF;
        await File.WriteAllBytesAsync(localPath, corruptedV1);
        File.SetLastWriteTimeUtc(localPath, originalMtime);
        Assert(new FileInfo(localPath).LastWriteTimeUtc.Ticks == originalMtime.Ticks, "Precondition: mtime ticks must match LocalState");

        byte[] gz0 = GzipCompress(ch0);
        byte[] gz1 = GzipCompress(ch1);
        byte[] gz2 = GzipCompress(ch2);
        byte[] gz3 = GzipCompress(ch3);

        long off0 = 0;
        long off1 = off0 + gz0.Length;
        long off2 = off1 + gz1.Length;
        long off3 = off2 + gz2.Length;

        byte[] packV2 = new byte[off3 + gz3.Length];
        Buffer.BlockCopy(gz0, 0, packV2, (int)off0, gz0.Length);
        Buffer.BlockCopy(gz1, 0, packV2, (int)off1, gz1.Length);
        Buffer.BlockCopy(gz2, 0, packV2, (int)off2, gz2.Length);
        Buffer.BlockCopy(gz3, 0, packV2, (int)off3, gz3.Length);

        var remoteV2 = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.204",
            BuildNumber = 204,
            Executable = "data.bin",
            TotalFiles = 1,
            TotalBytes = v2Bytes.Length,
            TotalCompressedBytes = packV2.Length,
            Chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 262144, Avg = 1048576, Max = 4194304 },
            Packs = new List<PackInfo>
            {
                new() { Name = "pack_204_1.bin", Url = "https://mock.gh/o/r/releases/download/game-win64-v204/pack_204_1.bin", Size = packV2.Length }
            },
            Files = new List<ManifestFile>
            {
                new()
                {
                    Path = "data.bin",
                    Size = v2Bytes.Length,
                    Sha256 = v2Sha,
                    Chunks = new List<ManifestChunk>
                    {
                        new() { Index = 0, Offset = 0, Size = ch0.Length, CompressedSize = gz0.Length, Sha256 = sha0, Pack = 0, PackOffset = off0 },
                        new() { Index = 1, Offset = ch0.Length, Size = ch1.Length, CompressedSize = gz1.Length, Sha256 = sha1, Pack = 0, PackOffset = off1 },
                        new() { Index = 2, Offset = ch0.Length + ch1.Length, Size = ch2.Length, CompressedSize = gz2.Length, Sha256 = sha2, Pack = 0, PackOffset = off2 },
                        new() { Index = 3, Offset = v1Bytes.Length, Size = ch3.Length, CompressedSize = gz3.Length, Sha256 = sha3, Pack = 0, PackOffset = off3 }
                    }
                }
            }
        };

        var requestedRanges = new List<(long start, long end)>();
        var handler = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.ToString().Contains("pack_204_1.bin"))
                return RangeBinaryResponse(req, packV2, (start, end) =>
                {
                    lock (requestedRanges) requestedRanges.Add((start, end));
                });
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var engine = new DeltaPatchEngine(http);

        var plan = await engine.AnalyzeDeltaAsync(installDir, remoteV2, forceFullHashCheck: false, progress: null, CancellationToken.None);
        Assert(plan.LocalIndex.ContainsKey(sha0) && plan.LocalIndex.ContainsKey(sha1) && plan.LocalIndex.ContainsKey(sha2),
            "Precondition: ch0, ch1, ch2 must all be trusted in plan.LocalIndex when mtime matches");
        Assert(!plan.LocalIndex.ContainsKey(sha3),
            "Precondition: new chunk ch3 must NOT be in plan.LocalIndex");

        await engine.ApplyDeltaUpdateAsync(installDir, remoteV2, plan, (_, _, _, _, _, _) => { }, CancellationToken.None);

        string actualSha = Sha256Hex(await File.ReadAllBytesAsync(localPath));
        Assert(actualSha == v2Sha, $"Final v2 SHA-256 mismatch: expected {v2Sha}, got {actualSha}");

        static bool Overlaps(long aStart, long aEnd, long bStart, long bEnd) => aStart <= bEnd && aEnd >= bStart;
        bool ch0Hit, ch1Hit, ch2Hit, ch3Hit;
        string rangesDump;
        lock (requestedRanges)
        {
            ch0Hit = requestedRanges.Any(r => Overlaps(r.start, r.end, off0, off0 + gz0.Length - 1));
            ch1Hit = requestedRanges.Any(r => Overlaps(r.start, r.end, off1, off1 + gz1.Length - 1));
            ch2Hit = requestedRanges.Any(r => Overlaps(r.start, r.end, off2, off2 + gz2.Length - 1));
            ch3Hit = requestedRanges.Any(r => Overlaps(r.start, r.end, off3, off3 + gz3.Length - 1));
            rangesDump = string.Join(", ", requestedRanges.Select(r => $"[{r.start}..{r.end}]"));
        }

        Assert(ch1Hit, $"Corrupt chunk ch1 must be re-downloaded (ranges: {rangesDump})");
        Assert(ch3Hit, $"New chunk ch3 must be downloaded (ranges: {rangesDump})");
        Assert(!ch0Hit, $"Healthy local chunk ch0 must NOT be re-downloaded (ranges: {rangesDump})");
        Assert(!ch2Hit, $"Healthy local chunk ch2 must NOT be re-downloaded (ranges: {rangesDump})");
    }
    finally { Directory.Delete(installDir, true); }
});

// =========================================================================
// TEST 20: Orphaned *.portal_tmp files are deleted automatically before EnsureFreeSpace and assembly
// =========================================================================
await RunTest("Orphaned *.portal_tmp files are deleted automatically before EnsureFreeSpace and assembly", async () =>
{
    string installDir = MakeTempDir("t20");
    try
    {
        string rootOrphan = Path.Combine(installDir, "old_big.portal_tmp");
        string dataDir = Path.Combine(installDir, "Data");
        string subOrphan = Path.Combine(dataDir, "stale.portal_tmp");
        string stagingDir = Path.Combine(installDir, DeltaPatchEngine.StagingDirName);
        string keepStagingFile = Path.Combine(stagingDir, "keep.tmp");

        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(stagingDir);
        await File.WriteAllTextAsync(rootOrphan, "stale-root-orphan");
        await File.WriteAllTextAsync(subOrphan, "stale-sub-orphan");
        await File.WriteAllTextAsync(keepStagingFile, "valid-staging-entry");

        byte[] chunk0 = MakePseudoRandomBytes(0x2001, 64 * 1024);
        string sha0 = Sha256Hex(chunk0);
        byte[] gz0 = GzipCompress(chunk0);

        var remote = new DeltaManifest
        {
            SchemaVersion = 2,
            GameId = "planet-discover",
            Version = "0.1.205",
            BuildNumber = 205,
            Executable = "game.bin",
            TotalFiles = 1,
            TotalBytes = chunk0.Length,
            TotalCompressedBytes = gz0.Length,
            Chunking = new ChunkingInfo { Algo = "gear-cdc-v1", Min = 65536, Avg = 262144, Max = 1048576 },
            Packs = new List<PackInfo>
            {
                new() { Name = "pack_205_1.bin", Url = "https://mock.gh/o/r/releases/download/game-win64-v205/pack_205_1.bin", Size = gz0.Length }
            },
            Files = new List<ManifestFile>
            {
                new()
                {
                    Path = "game.bin",
                    Size = chunk0.Length,
                    Sha256 = sha0,
                    Chunks = new List<ManifestChunk>
                    {
                        new() { Index = 0, Offset = 0, Size = chunk0.Length, CompressedSize = gz0.Length, Sha256 = sha0, Pack = 0, PackOffset = 0 }
                    }
                }
            }
        };

        var handler = new StubHttpHandler(req =>
        {
            if (req.RequestUri!.ToString().Contains("pack_205_1.bin"))
                return RangeBinaryResponse(req, gz0);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var engine = new DeltaPatchEngine(http);
        var plan = await engine.AnalyzeDeltaAsync(installDir, remote, forceFullHashCheck: false, progress: null, CancellationToken.None);

        bool sawOrphanDuringProgress = false;
        bool sawKeepStagingDuringProgress = false;
        await engine.ApplyDeltaUpdateAsync(installDir, remote, plan, (_, _, _, _, _, _) =>
        {
            if (File.Exists(rootOrphan) || File.Exists(subOrphan))
                Volatile.Write(ref sawOrphanDuringProgress, true);
            if (File.Exists(keepStagingFile))
                Volatile.Write(ref sawKeepStagingDuringProgress, true);
        }, CancellationToken.None);

        Assert(!sawOrphanDuringProgress, "Orphaned *.portal_tmp files must already be deleted before download/assembly progress runs");
        Assert(!File.Exists(rootOrphan), "Root orphaned old_big.portal_tmp must be deleted");
        Assert(!File.Exists(subOrphan), "Subfolder orphaned Data/stale.portal_tmp must be deleted");
        Assert(sawKeepStagingDuringProgress, "Orphan cleanup must skip .portal_staging_chunks and preserve keep.tmp during run");

        string installedPath = Path.Combine(installDir, "game.bin");
        Assert(File.Exists(installedPath), "Target file game.bin must be installed");
        string actualSha = Sha256Hex(await File.ReadAllBytesAsync(installedPath));
        Assert(actualSha == sha0, $"Installed game.bin SHA-256 mismatch: expected {sha0}, got {actualSha}");
    }
    finally { Directory.Delete(installDir, true); }
});

// =========================================================================
// TEST 21: app.js static guardrail for downloading statusText, Aplicando arquivos, and TENTAR NOVAMENTE
// =========================================================================
await RunTest("app.js static guardrail: downloading shows live st.statusText, Aplicando arquivos, and TENTAR NOVAMENTE on error", () =>
{
    string? repoRoot = FindRepoRoot(Directory.GetCurrentDirectory()) ?? FindRepoRoot(AppContext.BaseDirectory);
    Assert(repoRoot != null, "Could not locate repository root");

    string appJsPath = Path.Combine(repoRoot!, "Portal", "src", "PlanetDiscoverPortal", "wwwroot", "app.js");
    string appJs = File.ReadAllText(appJsPath);

    int downloadingStart = appJs.IndexOf("else if (st.state === 'downloading')", StringComparison.Ordinal);
    int updateStart = appJs.IndexOf("else if (st.state === 'update_available')", downloadingStart >= 0 ? downloadingStart : 0, StringComparison.Ordinal);
    int fallbackStart = appJs.IndexOf("} else {", updateStart >= 0 ? updateStart : 0, StringComparison.Ordinal);
    int errBlockStart = appJs.IndexOf("if (st.errorMessage)", fallbackStart >= 0 ? fallbackStart : 0, StringComparison.Ordinal);
    Assert(downloadingStart > 0 && updateStart > downloadingStart && fallbackStart > updateStart && errBlockStart > fallbackStart,
        "Could not locate downloading, update_available, and fallback branches in app.js");

    string downloadingBranch = appJs[downloadingStart..updateStart];
    string fallbackBranch = appJs[fallbackStart..errBlockStart];

    Assert(downloadingBranch.Contains("st.statusText", StringComparison.Ordinal),
        "downloading branch in app.js must render live st.statusText");
    Assert(!downloadingBranch.Contains("`Baixando atualização · ${pct}%`", StringComparison.Ordinal),
        "downloading branch in app.js must not use hardcoded-only 'Baixando atualização · ${pct}%'");
    Assert(downloadingBranch.Contains("'Aplicando arquivos...'", StringComparison.Ordinal),
        "downloading branch in app.js must display 'Aplicando arquivos...'");
    Assert(fallbackBranch.Contains("'TENTAR NOVAMENTE'", StringComparison.Ordinal),
        "fallback branch in app.js must render 'TENTAR NOVAMENTE' for installed error retry");

    return Task.CompletedTask;
});

Console.WriteLine($"\n=== PortalSelfUpdaterTests: {passed} PASS / {failed} FAIL ===");
return failed == 0 ? 0 : 1;

static string? FindRepoRoot(string startDir)
{
    var dir = new DirectoryInfo(startDir);
    while (dir != null)
    {
        if (File.Exists(Path.Combine(dir.FullName, ".github", "workflows", "build-portal.yml")))
            return dir.FullName;
        dir = dir.Parent;
    }
    return null;
}

sealed class StubHttpHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;
    public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(_handler(request));
}

sealed class DirectTestProgress<T> : IProgress<T>
{
    private readonly Action<T> _report;
    public DirectTestProgress(Action<T> report) => _report = report;
    public void Report(T value) => _report(value);
}

sealed class CountingSyncContext : SynchronizationContext
{
    public Action? OnDispatch { get; set; }
    public override void Post(SendOrPostCallback d, object? state)
    {
        OnDispatch?.Invoke();
        d(state);
    }
    public override void Send(SendOrPostCallback d, object? state)
    {
        OnDispatch?.Invoke();
        d(state);
    }
}
