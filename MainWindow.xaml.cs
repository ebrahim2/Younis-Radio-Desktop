using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace YounisRadioDesktop
{
    public partial class MainWindow : Window
    {
        private IslandWindow? _island;
        private Forms.NotifyIcon? _trayIcon;
        private bool _forceExit;

        public MainWindow()
        {
            InitializeComponent();
            SetupTrayIcon();
            Loaded += MainWindow_Loaded;
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon
            {
                Text = "يونس راديو v10",
                Visible = true
            };

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
            if (File.Exists(icoPath))
            {
                _trayIcon.Icon = new Drawing.Icon(icoPath);
            }
            else
            {
                _trayIcon.Icon = Drawing.SystemIcons.Application;
            }

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("فتح يونس راديو", null, (_, _) => Dispatcher.Invoke(RestoreMainWindow));
            menu.Items.Add("الجزيرة الذكية العائمة", null, (_, _) => Dispatcher.Invoke(ToggleIsland));
            menu.Items.Add("تشغيل / إيقاف مؤقت", null, (_, _) => Dispatcher.Invoke(() => SendCommandToWeb("toggle")));
            menu.Items.Add("المحطة التالية", null, (_, _) => Dispatcher.Invoke(() => SendCommandToWeb("next")));
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("إغلاق نهائي", null, (_, _) => Dispatcher.Invoke(ExitApp));

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(RestoreMainWindow);
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                string userDataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "YounisRadioV10"
                );
                var env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
                await WebView.EnsureCoreWebView2Async(env);

                string wwwPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");
                WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "app.younisradio.local",
                    wwwPath,
                    CoreWebView2HostResourceAccessKind.Allow
                );

                WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                WebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
                WebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;

                WebView.Source = new Uri("https://app.younisradio.local/index.html");
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    "تعذّر تشغيل محرك WebView2. تأكد من تثبيت Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                    "يونس راديو",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
        }

        private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.TryGetWebMessageAsString();
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;
                string type = root.TryGetProperty("type", out var tp) ? (tp.GetString() ?? "") : "";

                switch (type)
                {
                    case "playerState":
                        string title = root.TryGetProperty("title", out var t) ? (t.GetString() ?? "يونس راديو") : "يونس راديو";
                        string sub = root.TryGetProperty("subtitle", out var s) ? (s.GetString() ?? "") : "";
                        bool playing = root.TryGetProperty("playing", out var p) && p.GetBoolean();
                        bool muted = root.TryGetProperty("muted", out var m) && m.GetBoolean();
                        Dispatcher.Invoke(() => _island?.UpdatePlayerState(title, sub, playing, muted));
                        break;

                    case "islandNotify":
                        string kind = root.TryGetProperty("kind", out var k) ? (k.GetString() ?? "info") : "info";
                        string nt = root.TryGetProperty("title", out var nte) ? (nte.GetString() ?? "") : "";
                        string nb = root.TryGetProperty("body", out var nbe) ? (nbe.GetString() ?? "") : "";
                        string nu = root.TryGetProperty("actionUrl", out var nue) ? (nue.GetString() ?? "") : "";
                        Dispatcher.Invoke(() =>
                        {
                            EnsureIsland();
                            _island?.ShowEventNotification(kind, nt, nb, nu);
                        });
                        break;

                    case "toggleIsland":
                        Dispatcher.Invoke(ToggleIsland);
                        break;

                    case "openExternal":
                        string url = root.TryGetProperty("url", out var u) ? (u.GetString() ?? "") : "";
                        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                            url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        {
                            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                        }
                        break;
                }
            }
            catch
            {
                // Ignore malformed host messages
            }
        }

        public void SendCommandToWeb(string cmd)
        {
            if (WebView?.CoreWebView2 == null) return;
            string safe = cmd.Replace("'", "");
            WebView.CoreWebView2.ExecuteScriptAsync($"window.YounisHostCommand && window.YounisHostCommand('{safe}');");
        }

        private void EnsureIsland()
        {
            if (_island == null)
            {
                _island = new IslandWindow(this);
                _island.Closed += (_, _) => _island = null;
            }
            if (!_island.IsVisible)
            {
                _island.Show();
            }
        }

        private void ToggleIsland()
        {
            if (_island != null && _island.IsVisible)
            {
                _island.Hide();
            }
            else
            {
                EnsureIsland();
            }
        }

        public void RestoreMainWindow()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            if (!_forceExit)
            {
                e.Cancel = true;
                Hide();
                EnsureIsland();
            }
        }

        public void ExitApp()
        {
            _forceExit = true;
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            _island?.Close();
            Close();
            System.Windows.Application.Current.Shutdown();
        }
    }
}
