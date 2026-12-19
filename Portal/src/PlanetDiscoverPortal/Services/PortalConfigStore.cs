using System.IO;
using System.Text.Json;
using PlanetDiscoverPortal.Models;

namespace PlanetDiscoverPortal.Services;

public sealed class PortalConfigStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public string AppDataDir { get; }
    public string SettingsPath { get; }
    public PortalSettings Settings { get; private set; }

    public PortalConfigStore(string? customAppDataDir = null)
    {
        if (!string.IsNullOrWhiteSpace(customAppDataDir))
        {
            AppDataDir = customAppDataDir;
        }
        else
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            AppDataDir = Path.Combine(localAppData, "PlanetDiscoverPortal");
        }
        SettingsPath = Path.Combine(AppDataDir, "portal_settings.json");
        Directory.CreateDirectory(AppDataDir);
        Settings = Load();
    }

    private PortalSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var loaded = JsonSerializer.Deserialize<PortalSettings>(File.ReadAllText(SettingsPath));
                if (loaded != null && !string.IsNullOrWhiteSpace(loaded.InstallRootDir))
                    return loaded;
            }
        }
        catch { }

        string defaultRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PlanetDiscoverGames");
        return new PortalSettings { InstallRootDir = defaultRoot };
    }

    public void Save()
    {
        Directory.CreateDirectory(AppDataDir);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Settings, JsonOpts));
    }

    public string GetGameInstallDir(GameCatalogEntry game)
    {
        if (Settings.CustomGamePaths.TryGetValue(game.Id, out string? custom) && !string.IsNullOrWhiteSpace(custom))
            return custom;
        string folder = string.IsNullOrWhiteSpace(game.DefaultFolderName) ? game.Id : game.DefaultFolderName;
        return Path.Combine(Settings.InstallRootDir, folder);
    }

    public void SetGameInstallDir(string gameId, string dir)
    {
        Settings.CustomGamePaths[gameId] = dir;
        Save();
    }
}
