using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using PlanetDiscoverPortal.Services;

namespace PlanetDiscoverPortal;

public partial class MainWindow : Window
{
    private const int WM_GETMINMAXINFO = 0x0024;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 0x0002;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_DONOTROUND = 1;
    private const int DWMWCP_ROUND = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly PortalCoordinator _coordinator = new();
    private readonly PortalAccountService _accountService;
    private volatile bool _isClosed;

    public MainWindow()
    {
        InitializeComponent();
        _accountService = new PortalAccountService(_coordinator.ConfigStore);
        SourceInitialized += OnSourceInitialized;
        StateChanged += OnWindowStateChanged;
        Loaded += OnWindowLoaded;
        Activated += (_, _) => _ = _coordinator.OnWindowActivatedAsync();
        Closed += (_, _) =>
        {
            _isClosed = true;
            _coordinator.OnEventToUi -= SendEventToWebView;
            _coordinator.Dispose();
        };
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);

        try
        {
            int dark = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        }
        catch { }

        UpdateMaximizedPadding();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            ApplyMonitorWorkAreaBounds(hwnd, lParam);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private static void ApplyMonitorWorkAreaBounds(IntPtr hwnd, IntPtr lParam)
    {
        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor != IntPtr.Zero)
        {
            var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(monitor, ref monitorInfo))
            {
                RECT work = monitorInfo.rcWork;
                RECT mon = monitorInfo.rcMonitor;
                int workWidth = work.Right - work.Left;
                int workHeight = work.Bottom - work.Top;
                mmi.ptMaxPosition.X = work.Left - mon.Left;
                mmi.ptMaxPosition.Y = work.Top - mon.Top;
                mmi.ptMaxSize.X = workWidth;
                mmi.ptMaxSize.Y = workHeight;
                if (mmi.ptMaxTrackSize.X < workWidth) mmi.ptMaxTrackSize.X = workWidth;
                if (mmi.ptMaxTrackSize.Y < workHeight) mmi.ptMaxTrackSize.Y = workHeight;
            }
        }

        Marshal.StructureToPtr(mmi, lParam, true);
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizedPadding();
        SendEventToWebView("windowState", new { maximized = WindowState == WindowState.Maximized });
    }

    private void UpdateMaximizedPadding()
    {
        bool isMaximized = WindowState == WindowState.Maximized;
        RootFrameBorder.Padding = new Thickness(0);
        RootFrameBorder.BorderThickness = isMaximized ? new Thickness(0) : new Thickness(1);

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            try
            {
                int cornerPref = isMaximized ? DWMWCP_DONOTROUND : DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
            }
            catch { }
        }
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

        // Autoplay com som: o clique no botão play do Portal inicia o vídeo do teatro já com áudio
        var envOptions = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required"
        };
        var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, envOptions);
        await PortalWebView.EnsureCoreWebView2Async(env);

        var core = PortalWebView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;

        string wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        core.SetVirtualHostNameToFolderMapping("portal.local", wwwroot, CoreWebView2HostResourceAccessKind.Allow);
        core.WebMessageReceived += OnWebMessageReceived;
        core.NavigationCompleted += async (_, _) => await _coordinator.EnsureInitializedAsync();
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
                    SendEventToWebView("windowState", new { maximized = WindowState == WindowState.Maximized });
                    _ = _coordinator.EnsureInitializedAsync();
                    _ = PushAccountStateAsync();
                    break;
                case "windowDrag":
                    Dispatcher.BeginInvoke(() =>
                    {
                        var hwnd = new WindowInteropHelper(this).Handle;
                        if (hwnd != IntPtr.Zero)
                        {
                            ReleaseCapture();
                            SendMessage(hwnd, WM_NCLBUTTONDOWN, HTCAPTION, 0);
                        }
                    });
                    break;
                case "windowMinimize":
                    Dispatcher.BeginInvoke(() => WindowState = WindowState.Minimized);
                    break;
                case "windowToggleMaximize":
                    Dispatcher.BeginInvoke(() =>
                    {
                        WindowState = WindowState == WindowState.Maximized
                            ? WindowState.Normal
                            : WindowState.Maximized;
                    });
                    break;
                case "windowClose":
                    Dispatcher.BeginInvoke(Close);
                    break;
                case "refresh":
                    _ = _coordinator.RefreshAllAsync(userInitiated: true);
                    if (_accountService.HasSavedToken) _ = PushAccountStateAsync();
                    break;
                case "updatePortal":
                    _ = _coordinator.StartPortalSelfUpdateAsync();
                    break;
                case "cancelPortalUpdate":
                    _coordinator.CancelPortalSelfUpdate();
                    break;
                case "dismissPortalUpdate":
                    _coordinator.DismissPortalUpdateError();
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
                    bool minimizeOnPlay = root.TryGetProperty("minimizeOnPlay", out var mop) && mop.ValueKind == JsonValueKind.True;
                    _coordinator.LaunchGame(gameId);
                    if (minimizeOnPlay)
                        Dispatcher.BeginInvoke(() => WindowState = WindowState.Minimized);
                    break;
                case "openFolder":
                    _coordinator.OpenInstallFolder(gameId);
                    break;
                case "changeFolder":
                    var dlg = new OpenFolderDialog { Title = "Escolha a pasta de instalação do jogo" };
                    if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
                        _coordinator.ChangeInstallFolder(gameId, dlg.FolderName);
                    break;
                case "createShortcut":
                    CreateDesktopShortcutForGame(gameId);
                    break;
                case "uninstall":
                    if (MessageBox.Show(this, "Deseja realmente desinstalar este jogo do computador?", "Desinstalar", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                        _coordinator.UninstallGame(gameId);
                    break;
                case "openUrl":
                    string url = root.TryGetProperty("url", out var u) ? (u.GetString() ?? "") : "";
                    _coordinator.OpenExternalUrl(url);
                    break;
                case "authLogin":
                case "authRegister":
                case "authLogout":
                case "authForgotPassword":
                case "authResetPassword":
                case "authSetEmail":
                case "authChangePassword":
                case "dashboardRefresh":
                case "storeCheckout":
                    _ = HandleAccountOrStoreMessageAsync(action, root.Clone());
                    break;
            }
        }
        catch { }
    }

    private async Task PushAccountStateAsync()
    {
        try
        {
            var state = await _accountService.BuildAccountStatePayloadAsync();
            SendEventToWebView("accountState", state);
        }
        catch { }
    }

    private static string GetJsonString(JsonElement el, string prop, string fallback = "")
    {
        return el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            ? (v.GetString() ?? fallback)
            : fallback;
    }

    private static bool GetJsonBool(JsonElement el, string prop, bool fallback = false)
    {
        if (!el.TryGetProperty(prop, out var v)) return fallback;
        if (v.ValueKind == JsonValueKind.True) return true;
        if (v.ValueKind == JsonValueKind.False) return false;
        return fallback;
    }

    private static int GetJsonInt(JsonElement el, string prop, int fallback = 0)
    {
        return el.TryGetProperty(prop, out var v) && v.TryGetInt32(out int val) ? val : fallback;
    }

    private async Task HandleAccountOrStoreMessageAsync(string action, JsonElement root)
    {
        string requestId = GetJsonString(root, "requestId");
        PortalApiResponse res;
        bool shouldRefreshState = false;

        switch (action)
        {
            case "authLogin":
                res = await _accountService.LoginAsync(
                    GetJsonString(root, "login"),
                    GetJsonString(root, "password"),
                    GetJsonBool(root, "remember30d", true));
                shouldRefreshState = res.Ok;
                break;

            case "authRegister":
                res = await _accountService.RegisterAsync(
                    GetJsonString(root, "email"),
                    GetJsonString(root, "username"),
                    GetJsonString(root, "displayName"),
                    GetJsonString(root, "password"),
                    GetJsonBool(root, "remember30d", true));
                shouldRefreshState = res.Ok;
                break;

            case "authLogout":
                res = await _accountService.LogoutAsync(GetJsonBool(root, "all", false));
                shouldRefreshState = true;
                break;

            case "authForgotPassword":
                res = await _accountService.ForgotPasswordAsync(GetJsonString(root, "login"));
                break;

            case "authResetPassword":
                res = await _accountService.ResetPasswordAsync(
                    GetJsonString(root, "login"),
                    GetJsonString(root, "code"),
                    GetJsonString(root, "newPassword"));
                break;

            case "authSetEmail":
                res = await _accountService.SetEmailAsync(GetJsonString(root, "email"));
                shouldRefreshState = res.Ok;
                break;

            case "authChangePassword":
                res = await _accountService.ChangePasswordAsync(
                    GetJsonString(root, "currentPassword"),
                    GetJsonString(root, "newPassword"),
                    GetJsonBool(root, "remember30d", true));
                shouldRefreshState = res.Ok;
                break;

            case "dashboardRefresh":
                res = await _accountService.GetDashboardAsync();
                if (res.Ok)
                {
                    SendEventToWebView("accountState", new
                    {
                        authenticated = true,
                        apiBaseUrl = _accountService.ApiBaseUrl,
                        dashboard = res.Data
                    });
                }
                else if (res.Status == 401)
                {
                    SendEventToWebView("accountState", new
                    {
                        authenticated = false,
                        apiBaseUrl = _accountService.ApiBaseUrl,
                        dashboard = (object?)null
                    });
                }
                break;

            case "storeCheckout":
                res = await _accountService.CheckoutStoreAsync(
                    GetJsonString(root, "sku"),
                    Math.Max(1, GetJsonInt(root, "quantity", 1)),
                    GetJsonString(root, "paymentMethod", "card"),
                    GetJsonString(root, "currency", "USD"));
                shouldRefreshState = res.Ok || res.Status == 401;
                break;

            default:
                return;
        }

        if (!string.IsNullOrEmpty(requestId))
        {
            SendEventToWebView("apiResponse", new
            {
                requestId,
                action,
                status = res.Status,
                ok = res.Ok,
                data = res.Data
            });
        }

        if (shouldRefreshState)
            await PushAccountStateAsync();
    }

    private void CreateDesktopShortcutForGame(string gameId)
    {
        try
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string portalExe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "PlanetDiscoverPortal.exe");
            string shortcutPath = Path.Combine(desktop, "Planets Discover.lnk");
            string script = $"$s=(New-Object -COM WScript.Shell).CreateShortcut('{shortcutPath.Replace("'", "''")}');" +
                            $"$s.TargetPath='{portalExe.Replace("'", "''")}';" +
                            $"$s.WorkingDirectory='{Path.GetDirectoryName(portalExe)?.Replace("'", "''")}';" +
                            $"$s.IconLocation='{portalExe.Replace("'", "''")},0';" +
                            "$s.Save();";
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -WindowStyle Hidden -Command \"{script}\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
            SendEventToWebView("toast", new { text = "Atalho criado na Área de Trabalho!" });
        }
        catch { }
    }

    private void SendEventToWebView(string eventName, object payload)
    {
        if (_isClosed) return;

        var dispatcher = Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        string json;
        try
        {
            // Serializa fora da UI thread para não travar o WPF e capturar um snapshot consistente do payload.
            json = JsonSerializer.Serialize(new { type = eventName, payload });
        }
        catch
        {
            return;
        }

        try
        {
            dispatcher.BeginInvoke(() =>
            {
                if (_isClosed) return;
                try
                {
                    var core = PortalWebView?.CoreWebView2;
                    if (core == null) return;
                    core.PostWebMessageAsJson(json);
                }
                catch { }
            });
        }
        catch { }
    }
}
