using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using PlanetDiscoverPortal.Services;

namespace PlanetDiscoverPortal;

public partial class MainWindow : Window
{
    private readonly PortalCoordinator _coordinator = new();

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnWindowLoaded;
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        _coordinator.OnEventToUi += SendEventToWebView;
        _coordinator.OnRequestAppShutdown += () => Dispatcher.BeginInvoke(() => Application.Current.Shutdown());

        string userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PlanetDiscoverPortal",
            "WebView2Data");
        Directory.CreateDirectory(userDataFolder);

        var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
        await PortalWebView.EnsureCoreWebView2Async(env);

        var core = PortalWebView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;

        string wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        core.SetVirtualHostNameToFolderMapping("portal.local", wwwroot, CoreWebView2HostResourceAccessKind.Allow);
        core.WebMessageReceived += OnWebMessageReceived;
        core.NavigationCompleted += async (_, _) => await _coordinator.InitializeAsync();
        core.Navigate("https://portal.local/index.html");
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            string action = root.TryGetProperty("action", out var a) ? (a.GetString() ?? "") : "";
            string gameId = root.TryGetProperty("gameId", out var g) ? (g.GetString() ?? "") : "";

            switch (action)
            {
                case "ready":
                    SendEventToWebView("snapshot", _coordinator.GetFullSnapshotPayload());
                    break;
                case "refresh":
                    _ = _coordinator.RefreshAllAsync();
                    break;
                case "updatePortal":
                    _ = _coordinator.DownloadAndInstallPortalUpdateAsync();
                    break;
                case "cancelPortalUpdate":
                    _coordinator.CancelPortalUpdate();
                    break;
                case "installOrUpdate":
                    _ = _coordinator.InstallOrUpdateGameAsync(gameId, forceRepair: false);
                    break;
                case "repair":
                    _ = _coordinator.InstallOrUpdateGameAsync(gameId, forceRepair: true);
                    break;
                case "cancel":
                    _coordinator.CancelOperation(gameId);
                    break;
                case "play":
                    _coordinator.LaunchGame(gameId);
                    break;
                case "openFolder":
                    _coordinator.OpenInstallFolder(gameId);
                    break;
                case "changeFolder":
                    var dlg = new OpenFolderDialog { Title = "Escolha a pasta de instalação do jogo" };
                    if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
                        _coordinator.ChangeInstallFolder(gameId, dlg.FolderName);
                    break;
                case "uninstall":
                    if (MessageBox.Show(this, "Deseja realmente desinstalar este jogo do computador?", "Desinstalar", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                        _coordinator.UninstallGame(gameId);
                    break;
                case "openUrl":
                    string url = root.TryGetProperty("url", out var u) ? (u.GetString() ?? "") : "";
                    _coordinator.OpenExternalUrl(url);
                    break;
            }
        }
        catch { }
    }

    private void SendEventToWebView(string eventName, object payload)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (PortalWebView.CoreWebView2 == null) return;
            string json = JsonSerializer.Serialize(new { type = eventName, payload });
            PortalWebView.CoreWebView2.PostWebMessageAsJson(json);
        });
    }
}
