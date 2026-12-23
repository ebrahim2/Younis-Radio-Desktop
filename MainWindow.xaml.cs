using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using WinForms = System.Windows.Forms;

namespace YounisRadioDesktop;

public partial class MainWindow : Window
{
    private WinForms.NotifyIcon? _trayIcon;
    private IslandWindow? _island;
    private bool _reallyExiting;

    public MainWindow()
    {
        InitializeComponent();
        SetupTrayIcon();
        SetupIsland();
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) { _island?.Show(); if (_island != null) _island.Topmost = true; } };
    }

    private void SetupTrayIcon()
    {
        var icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
        _trayIcon = new WinForms.NotifyIcon
        {
            Text = "يونس راديو v14.6",
            Visible = true,
            Icon = File.Exists(icoPath) ? new System.Drawing.Icon(icoPath) : System.Drawing.SystemIcons.Application
        };
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("فتح يونس راديو", null, (_, _) => RestoreMainWindow());
        menu.Items.Add("تشغيل / إيقاف مؤقت", null, (_, _) => SendHostCommand("toggle"));
        menu.Items.Add("القناة التالية", null, (_, _) => SendHostCommand("next"));
        menu.Items.Add("القناة السابقة", null, (_, _) => SendHostCommand("prev"));
        menu.Items.Add("إظهار / إخفاء الجزيرة العائمة", null, (_, _) => ToggleIsland());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("خروج نهائي", null, (_, _) =>
        {
            _reallyExiting = true;
            _island?.Close();
            if (_trayIcon != null) _trayIcon.Visible = false;
            System.Windows.Application.Current.Shutdown();
        });
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => RestoreMainWindow();
    }

    private void SetupIsland()
    {
        _island = new IslandWindow();
        _island.CommandRequested += (cmd, val) => SendHostCommand(cmd, val);
        _island.RestoreRequested += RestoreMainWindow;
    }

    private void ToggleIsland()
    {
        Dispatcher.Invoke(() =>
        {
            if (_island == null) return;
            if (_island.IsVisible) _island.Hide();
            else _island.Show();
        });
    }

    private void RestoreMainWindow()
    {
        Dispatcher.Invoke(() =>
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        });
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YounisRadioDesktop",
            "WebView2Data"
        );
        var env = await CoreWebView2Environment.CreateAsync(null, userData);
        await WebView.EnsureCoreWebView2Async(env);

        var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "app.younisradio.local",
            wwwroot,
            CoreWebView2HostResourceAccessKind.Allow
        );

        WebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
        WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;

        WebView.CoreWebView2.PermissionRequested += (_, args) =>
        {
            if (args.PermissionKind == CoreWebView2PermissionKind.Geolocation ||
                args.PermissionKind == CoreWebView2PermissionKind.Notifications ||
                args.PermissionKind == CoreWebView2PermissionKind.ClipboardRead)
            {
                args.State = CoreWebView2PermissionState.Allow;
            }
        };

        WebView.CoreWebView2.WebMessageReceived += (_, args) => HandleWebMessage(args.WebMessageAsJson);
        WebView.Source = new Uri("https://app.younisradio.local/index.html");
    }

    private void HandleWebMessage(string rawJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var tProp) ? tProp.GetString() : "";
            if (!root.TryGetProperty("payload", out var payload)) return;

            if (type == "toggleIsland")
            {
                ToggleIsland();
            }
            else if (type == "state")
            {
                var name = payload.TryGetProperty("name", out var nP) ? nP.GetString() ?? "" : "";
                var status = payload.TryGetProperty("status", out var sP) ? sP.GetString() ?? "" : "";
                var playing = payload.TryGetProperty("isPlaying", out var plP) && plP.GetBoolean();
                var vol = payload.TryGetProperty("volume", out var vP) && vP.TryGetInt32(out var vv) ? vv : 80;
                var muted = payload.TryGetProperty("muted", out var mP) && mP.ValueKind == JsonValueKind.True;
                var pName = payload.TryGetProperty("nextPrayerName", out var pnP) ? pnP.GetString() ?? "" : "";
                var pCd = payload.TryGetProperty("nextPrayerCountdown", out var pcP) ? pcP.GetString() ?? "" : "";
                var pBadge = !string.IsNullOrWhiteSpace(pName) ? $"🕌 {pName} {pCd}".Trim() : "";
                var sleepRem = payload.TryGetProperty("sleepRemaining", out var slP) ? slP.GetString() ?? "" : "";
                var tasbih = payload.TryGetProperty("tasbih", out var tsP) && tsP.TryGetInt32(out var tv) ? tv : 0;

                System.Collections.Generic.List<(string Id, string Name)>? favs = null;
                if (payload.TryGetProperty("favorites", out var fArr) && fArr.ValueKind == JsonValueKind.Array)
                {
                    favs = new System.Collections.Generic.List<(string Id, string Name)>();
                    int cnt = 0;
                    foreach (var el in fArr.EnumerateArray())
                    {
                        if (cnt++ >= 6) break;
                        var fid = el.TryGetProperty("id", out var idP) ? idP.GetString() ?? "" : "";
                        var fnm = el.TryGetProperty("name", out var nmP) ? nmP.GetString() ?? "" : "";
                        if (!string.IsNullOrWhiteSpace(fid) && !string.IsNullOrWhiteSpace(fnm))
                            favs.Add((fid, fnm));
                    }
                }
                _island?.UpdateFullState(name, status, playing, vol, muted, pBadge, sleepRem, tasbih, favs);
            }
            else if (type == "themeUpdate")
            {
                var card = payload.TryGetProperty("card", out var cP) ? cP.GetString() ?? "#0A2623" : "#0A2623";
                var acc = payload.TryGetProperty("accent", out var aP) ? aP.GetString() ?? "#27D99B" : "#27D99B";
                var txt = payload.TryGetProperty("text", out var txP) ? txP.GetString() ?? "#FFFFFF" : "#FFFFFF";
                var isLight = payload.TryGetProperty("isLight", out var lP) && lP.ValueKind == JsonValueKind.True;
                _island?.ApplyTheme(card, acc, txt, isLight);
            }
            else if (type == "prayerAlert")
            {
                var title = payload.TryGetProperty("prayerName", out var pP) ? pP.GetString() ?? "تذكير الصلاة" : "تذكير الصلاة";
                var msg = payload.TryGetProperty("message", out var mP) ? mP.GetString() ?? "" : "";
                _island?.ShowAlert($"🕌 {title}", msg);
                _trayIcon?.ShowBalloonTip(6000, title, msg, WinForms.ToolTipIcon.Info);
            }
        }
        catch { }
    }

    private void SendHostCommand(string cmd, object? value = null)
    {
        Dispatcher.Invoke(() =>
        {
            if (WebView.CoreWebView2 == null) return;
            var msg = JsonSerializer.Serialize(new { cmd, value });
            WebView.CoreWebView2.PostWebMessageAsJson(msg);
        });
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_reallyExiting)
        {
            e.Cancel = true;
            Hide();
            _island?.Show();
            _trayIcon?.ShowBalloonTip(3000, "يونس راديو v14.6", "التطبيق مستمر في العمل بالخلفية مع الجزيرة العائمة.", WinForms.ToolTipIcon.Info);
        }
    }
}
