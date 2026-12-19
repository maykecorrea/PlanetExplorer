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
