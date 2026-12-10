using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WpfBrush = System.Windows.Media.SolidColorBrush;
using WpfColor = System.Windows.Media.Color;

namespace YounisRadioDesktop
{
    public partial class IslandWindow : Window
    {
        private readonly MainWindow _owner;
        private readonly DispatcherTimer _collapseTimer;
        private readonly DispatcherTimer _eventTimer;
        private readonly DispatcherTimer _waveTimer;
        private readonly Random _rng = new();
        private bool _isPlaying;
        private string _eventUrl = "";

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public IslandWindow(MainWindow owner)
        {
            InitializeComponent();
            _owner = owner;

            // Position cleanly at top-center of primary screen
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - Width) / 2.0;
            Top = area.Top + 10;

            _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            _collapseTimer.Tick += (_, _) =>
            {
                _collapseTimer.Stop();
                ExpandedBar.Visibility = Visibility.Collapsed;
            };

            _eventTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            _eventTimer.Tick += (_, _) =>
            {
                _eventTimer.Stop();
                EventBanner.Visibility = Visibility.Collapsed;
                _eventUrl = "";
                PillBorder.BorderBrush = new WpfBrush(WpfColor.FromArgb(0x66, 0x34, 0xD3, 0x99));
            };

            _waveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            _waveTimer.Tick += (_, _) =>
            {
                if (_isPlaying)
                {
                    Bar1.Height = _rng.Next(6, 17);
                    Bar2.Height = _rng.Next(8, 20);
                    Bar3.Height = _rng.Next(6, 17);
                }
                else
                {
                    Bar1.Height = 5;
                    Bar2.Height = 5;
                    Bar3.Height = 5;
                }
            };
            _waveTimer.Start();

            SourceInitialized += (_, _) => ApplyWindows11Styling();
        }

        private void ApplyWindows11Styling()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
            }
            catch
            {
                // Safe fallback on Windows 10
            }
        }

        public void UpdatePlayerState(string title, string subtitle, bool playing, bool muted)
        {
            _isPlaying = playing;
            StationTitle.Text = title;
            StationSub.Text = subtitle;
            PlayPauseIcon.Data = Geometry.Parse(playing
                ? "M6,19H10V5H6V19ZM14,5V19H18V5H14Z"
                : "M8,5V19L19,12Z");
            MuteIcon.Data = Geometry.Parse(muted
                ? "M16.5,12C16.5,10.23 15.48,8.71 14,7.97V10.18L16.45,12.63C16.48,12.43 16.5,12.22 16.5,12ZM19,12C19,12.94 18.8,13.82 18.46,14.64L19.97,16.15C20.62,14.91 21,13.5 21,12C21,7.72 18,4.14 14,3.23V5.29C16.89,6.15 19,8.83 19,12ZM4.27,3L3,4.27L7.73,9H3V15H7L12,20V13.27L16.25,17.53C15.58,18.04 14.83,18.46 14,18.7V20.77C15.38,20.45 16.63,19.82 17.68,18.96L19.73,21L21,19.73L12,10.73L4.27,3ZM12,4L9.91,6.09L12,8.18V4Z"
                : "M3,9V15H7L12,20V4L7,9H3ZM16.5,12C16.5,10.23 15.48,8.71 14,7.97V16.02C15.48,15.29 16.5,13.77 16.5,12Z");
        }

        public void ShowEventNotification(string kind, string title, string body, string actionUrl)
        {
            _eventUrl = actionUrl ?? "";
            EventTitle.Text = title;
            EventBody.Text = body;
            EventBody.Visibility = string.IsNullOrWhiteSpace(body) ? Visibility.Collapsed : Visibility.Visible;
            EventBanner.Visibility = Visibility.Visible;

            var accent = kind switch
            {
                "prayer" => WpfColor.FromRgb(0xF5, 0x9E, 0x0B),
                "update" => WpfColor.FromRgb(0x34, 0xD3, 0x99),
                "record" => WpfColor.FromRgb(0xEF, 0x44, 0x44),
                _ => WpfColor.FromRgb(0x38, 0xBD, 0xF8)
            };
            PillBorder.BorderBrush = new WpfBrush(accent);
            _eventTimer.Stop();
            _eventTimer.Start();
        }

        private void Window_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            _collapseTimer.Stop();
            ExpandedBar.Visibility = Visibility.Visible;
        }

        private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }

        private void Pill_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void EventBanner_Click(object sender, MouseButtonEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_eventUrl) && _eventUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                try { Process.Start(new ProcessStartInfo(_eventUrl) { UseShellExecute = true }); } catch { }
            }
            else
            {
                _owner.RestoreMainWindow();
            }
            EventBanner.Visibility = Visibility.Collapsed;
            _eventTimer.Stop();
        }

        private void PlayPause_Click(object sender, RoutedEventArgs e) => _owner.SendCommandToWeb("toggle");
        private void Prev_Click(object sender, RoutedEventArgs e) => _owner.SendCommandToWeb("prev");
        private void Next_Click(object sender, RoutedEventArgs e) => _owner.SendCommandToWeb("next");
        private void Mute_Click(object sender, RoutedEventArgs e) => _owner.SendCommandToWeb("mute");
        private void OpenMain_Click(object sender, RoutedEventArgs e) => _owner.RestoreMainWindow();
        private void CloseIsland_Click(object sender, RoutedEventArgs e) => Hide();
    }
}
