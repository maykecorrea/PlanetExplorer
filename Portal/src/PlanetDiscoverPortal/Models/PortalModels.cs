using System.Text.Json.Serialization;

namespace PlanetDiscoverPortal.Models;

public sealed class PortalCatalog
{
    [JsonPropertyName("portalName")] public string PortalName { get; set; } = "Portal Planet Discover";
    [JsonPropertyName("portalVersion")] public string PortalVersion { get; set; } = "1.0.0";
    [JsonPropertyName("portalRepo")] public string PortalRepo { get; set; } = "maykecorrea/PlanetDiscover-Releases";
    [JsonPropertyName("portalReleaseTag")] public string PortalReleaseTag { get; set; } = "portal-latest";
    [JsonPropertyName("supportUrl")] public string SupportUrl { get; set; } = "";
    [JsonPropertyName("games")] public List<GameCatalogEntry> Games { get; set; } = new();
}

public sealed class GameCatalogEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("subtitle")] public string Subtitle { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "coming_soon";
    [JsonPropertyName("tagline")] public string Tagline { get; set; } = "";
    [JsonPropertyName("genre")] public string Genre { get; set; } = "";
    [JsonPropertyName("accentColor")] public string AccentColor { get; set; } = "#28E0FF";
    [JsonPropertyName("secondaryColor")] public string SecondaryColor { get; set; } = "#FFB830";
    [JsonPropertyName("badge")] public string Badge { get; set; } = "";
    [JsonPropertyName("manifestUrl")] public string ManifestUrl { get; set; } = "";
    [JsonPropertyName("executableRelativePath")] public string ExecutableRelativePath { get; set; } = "";
    [JsonPropertyName("defaultFolderName")] public string DefaultFolderName { get; set; } = "";
    [JsonPropertyName("minRequirements")] public GameRequirements? MinRequirements { get; set; }
}

public sealed class GameRequirements
{
    [JsonPropertyName("os")] public string Os { get; set; } = "";
    [JsonPropertyName("cpu")] public string Cpu { get; set; } = "";
    [JsonPropertyName("ram")] public string Ram { get; set; } = "";
    [JsonPropertyName("gpu")] public string Gpu { get; set; } = "";
    [JsonPropertyName("storage")] public string Storage { get; set; } = "";
}

public sealed class DeltaManifest
{
    [JsonPropertyName("schemaVersion")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("gameId")] public string GameId { get; set; } = "";
    [JsonPropertyName("version")] public string Version { get; set; } = "0.0.0";
    [JsonPropertyName("buildNumber")] public int BuildNumber { get; set; }
    [JsonPropertyName("releasedAt")] public string ReleasedAt { get; set; } = "";
    [JsonPropertyName("changelog")] public string Changelog { get; set; } = "";
    [JsonPropertyName("executable")] public string Executable { get; set; } = "";
    [JsonPropertyName("chunkSizeBytes")] public int ChunkSizeBytes { get; set; } = 8 * 1024 * 1024;
    [JsonPropertyName("totalFiles")] public int TotalFiles { get; set; }
    [JsonPropertyName("totalBytes")] public long TotalBytes { get; set; }
    [JsonPropertyName("totalCompressedBytes")] public long TotalCompressedBytes { get; set; }
    [JsonPropertyName("files")] public List<ManifestFile> Files { get; set; } = new();

    // ---- Schema 2 (manifest.v2.json): blocos de conteúdo variável (CDC) empacotados em "packs" baixados via HTTP Range ----
    [JsonPropertyName("codec")] public string Codec { get; set; } = "gzip";
    [JsonPropertyName("chunking")] public ChunkingInfo? Chunking { get; set; }
    [JsonPropertyName("packs")] public List<PackInfo> Packs { get; set; } = new();

    /// <summary>Só existe no manifesto INSTALADO: tamanho + data de modificação de cada arquivo logo após aplicar a atualização
    /// (permite confiar nos blocos locais sem recalcular SHA-256 de 4 GB a cada update).</summary>
    [JsonPropertyName("localState")] public Dictionary<string, LocalFileState>? LocalState { get; set; }
}

public sealed class ChunkingInfo
{
    [JsonPropertyName("algo")] public string Algo { get; set; } = "gear-cdc-v1";
    [JsonPropertyName("min")] public int Min { get; set; }
    [JsonPropertyName("avg")] public int Avg { get; set; }
    [JsonPropertyName("max")] public int Max { get; set; }
}

public sealed class PackInfo
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
}

public sealed class LocalFileState
{
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("mtimeTicks")] public long MtimeTicks { get; set; }
}

public sealed class ManifestFile
{
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = "";
    [JsonPropertyName("chunks")] public List<ManifestChunk> Chunks { get; set; } = new();
}

public sealed class ManifestChunk
{
    [JsonPropertyName("index")] public int Index { get; set; }
    [JsonPropertyName("offset")] public long Offset { get; set; }
    [JsonPropertyName("size")] public int Size { get; set; }
    [JsonPropertyName("compressedSize")] public int CompressedSize { get; set; }
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = "";
    [JsonPropertyName("assetName")] public string AssetName { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    /// <summary>Schema 2: índice em DeltaManifest.Packs (-1 = schema 1, usa Url).</summary>
    [JsonPropertyName("pack")] public int Pack { get; set; } = -1;
    /// <summary>Schema 2: deslocamento (bytes) do bloco comprimido dentro do pack.</summary>
    [JsonPropertyName("packOffset")] public long PackOffset { get; set; }
}

public sealed class PortalSettings
{
    [JsonPropertyName("installRootDir")] public string InstallRootDir { get; set; } = "";
    [JsonPropertyName("customGamePaths")] public Dictionary<string, string> CustomGamePaths { get; set; } = new();
    [JsonPropertyName("apiBaseUrl")] public string ApiBaseUrl { get; set; } = "https://167-172-205-195.sslip.io";
}

public sealed class DeltaPlan
{
    public int FilesUpToDate { get; set; }
    public int FilesToPatch { get; set; }
    public int ChunksReusedLocally { get; set; }
    public int ChunksToDownload { get; set; }
    public long DownloadCompressedBytes { get; set; }
    public long TotalGameBytes { get; set; }
    public List<ManifestFile> FilesNeedingUpdate { get; set; } = new();
    public List<string> ObsoleteRelativePaths { get; set; } = new();
    public Dictionary<string, HashSet<int>> IntactLocalChunkIndicesByFile { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>sha256 do bloco -> onde ele já existe no disco (qualquer arquivo/offset).</summary>
    public Dictionary<string, LocalChunkSource> LocalIndex { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public long ReusedLocalBytes { get; set; }
}

public sealed class LocalChunkSource
{
    public string RelativePath { get; set; } = "";
    public long Offset { get; set; }
    public int Size { get; set; }
}

public sealed class GameStateSnapshot
{
    [JsonPropertyName("gameId")] public string GameId { get; set; } = "";
    [JsonPropertyName("state")] public string State { get; set; } = "not_installed";
    [JsonPropertyName("installedVersion")] public string InstalledVersion { get; set; } = "";
    [JsonPropertyName("remoteVersion")] public string RemoteVersion { get; set; } = "";
    [JsonPropertyName("changelog")] public string Changelog { get; set; } = "";
    [JsonPropertyName("releasedAt")] public string ReleasedAt { get; set; } = "";
    [JsonPropertyName("installDir")] public string InstallDir { get; set; } = "";
    [JsonPropertyName("totalGameBytes")] public long TotalGameBytes { get; set; }
    [JsonPropertyName("deltaDownloadBytes")] public long DeltaDownloadBytes { get; set; }
    [JsonPropertyName("progressPercent")] public double ProgressPercent { get; set; }
    [JsonPropertyName("downloadedBytes")] public long DownloadedBytes { get; set; }
    [JsonPropertyName("speedBytesPerSec")] public double SpeedBytesPerSec { get; set; }
    [JsonPropertyName("etaSeconds")] public double EtaSeconds { get; set; } = -1;
    [JsonPropertyName("hasResumeData")] public bool HasResumeData { get; set; }
    [JsonPropertyName("resumedBytes")] public long ResumedBytes { get; set; }
    [JsonPropertyName("statusText")] public string StatusText { get; set; } = "";
    [JsonPropertyName("errorMessage")] public string ErrorMessage { get; set; } = "";
    [JsonPropertyName("isCheckingUpdate")] public bool IsCheckingUpdate { get; set; }
    [JsonPropertyName("updateCheckFailed")] public bool UpdateCheckFailed { get; set; }
}

public sealed class PortalReleaseInfo
{
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("releaseTag")] public string ReleaseTag { get; set; } = "";
    [JsonPropertyName("releasedAt")] public string ReleasedAt { get; set; } = "";
    [JsonPropertyName("setupFileName")] public string SetupFileName { get; set; } = "PlanetDiscoverPortalSetup.exe";
    [JsonPropertyName("setupUrl")] public string SetupUrl { get; set; } = "";
    [JsonPropertyName("fallbackSetupUrl")] public string FallbackSetupUrl { get; set; } = "";
    [JsonPropertyName("setupSha256")] public string SetupSha256 { get; set; } = "";
    [JsonPropertyName("setupSize")] public long SetupSize { get; set; }
    [JsonPropertyName("portableFileName")] public string PortableFileName { get; set; } = "PlanetDiscoverPortal-win64-portable.zip";
    [JsonPropertyName("portableUrl")] public string PortableUrl { get; set; } = "";
    [JsonPropertyName("fallbackPortableUrl")] public string FallbackPortableUrl { get; set; } = "";
    [JsonPropertyName("portableSha256")] public string PortableSha256 { get; set; } = "";
    [JsonPropertyName("portableSize")] public long PortableSize { get; set; }
}

public sealed class PortalUpdateSnapshot
{
    [JsonPropertyName("state")] public string State { get; set; } = "idle"; // idle | checking | available | downloading | installing | error
    [JsonPropertyName("localVersion")] public string LocalVersion { get; set; } = "1.0.0";
    [JsonPropertyName("remoteVersion")] public string RemoteVersion { get; set; } = "";
    [JsonPropertyName("downloadUrl")] public string DownloadUrl { get; set; } = "";
    [JsonPropertyName("progressPercent")] public double ProgressPercent { get; set; }
    [JsonPropertyName("downloadedBytes")] public long DownloadedBytes { get; set; }
    [JsonPropertyName("totalBytes")] public long TotalBytes { get; set; }
    [JsonPropertyName("speedBytesPerSec")] public double SpeedBytesPerSec { get; set; }
    [JsonPropertyName("statusText")] public string StatusText { get; set; } = "";
    [JsonPropertyName("errorMessage")] public string ErrorMessage { get; set; } = "";
}
