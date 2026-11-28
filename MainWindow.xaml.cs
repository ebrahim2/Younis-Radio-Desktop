using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace YounisRadioDesktop
{
    public class RadioStateDto
    {
        public string Name { get; set; } = "يونس راديو";
        public string Status { get; set; } = "جاهز للتشغيل";
        public bool IsPlaying { get; set; }
        public bool Muted { get; set; }
        public string Emoji { get; set; } = "🕌";
        public int Tasbih { get; set; }
    }

    public partial class MainWindow : Window
    {
        private IslandWindow? _island;
        private bool _forceClose;
        private bool _webReady;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        public void AttachIsland(IslandWindow island)
        {
            _island = island;
        }

        public void ForceClose()
        {
            _forceClose = true;
            Close();
        }

        private void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (!_forceClose)
            {
                // Minimize/hide to tray so Radio keeps playing seamlessly with the Floating Edge Island!
                e.Cancel = true;
                Hide();
            }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                string userDataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "YounisRadioDesktop",
                    "WebView2Data"
                );
                Directory.CreateDirectory(userDataDir);

                var env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
                await RadioWebView.EnsureCoreWebView2Async(env);

                var core = RadioWebView.CoreWebView2;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = true;

                // Auto-grant Geolocation & Notifications inside our own trusted app
                core.PermissionRequested += (_, args) =>
                {
                    if (args.PermissionKind == CoreWebView2PermissionKind.Geolocation ||
                        args.PermissionKind == CoreWebView2PermissionKind.Notifications)
                    {
                        args.State = CoreWebView2PermissionState.Allow;
                    }
                };

                core.WebMessageReceived += Core_WebMessageReceived;

                string wwwrootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot");
                if (Directory.Exists(wwwrootPath))
                {
                    core.SetVirtualHostNameToFolderMapping(
                        "app.younisradio.local",
                        wwwrootPath,
                        CoreWebView2HostResourceAccessKind.Allow
                    );
                    core.Navigate("https://app.younisradio.local/index.html");
                }
                else
                {
                    core.Navigate("https://ebrahim2.github.io/Younis-Radio-Web/");
                }

                _webReady = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "تأكد من وجود Microsoft Edge WebView2 Runtime على جهازك.\n" + ex.Message,
                    "يونس راديو",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
        }

        private void Core_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                var root = doc.RootElement;
                if (root.TryGetProperty("type", out var tProp) && tProp.GetString() == "state" &&
                    root.TryGetProperty("payload", out var p))
                {
                    var dto = new RadioStateDto
                    {
                        Name = p.TryGetProperty("name", out var n) ? (n.GetString() ?? "يونس راديو") : "يونس راديو",
                        Status = p.TryGetProperty("status", out var s) ? (s.GetString() ?? "") : "",
                        IsPlaying = p.TryGetProperty("isPlaying", out var ip) && ip.GetBoolean(),
                        Muted = p.TryGetProperty("muted", out var m) && m.GetBoolean(),
                        Emoji = p.TryGetProperty("emoji", out var em) ? (em.GetString() ?? "🕌") : "🕌",
                        Tasbih = p.TryGetProperty("tasbih", out var tb) ? tb.GetInt32() : 0
                    };
                    Dispatcher.Invoke(() => _island?.ApplyLiveState(dto));
                }
            }
            catch { }
        }

        public void SendHostCommand(string cmd)
        {
            if (!_webReady || RadioWebView.CoreWebView2 == null) return;
            try
            {
                string json = JsonSerializer.Serialize(new { cmd });
                RadioWebView.CoreWebView2.PostWebMessageAsJson(json);
            }
            catch { }
        }
    }
}
