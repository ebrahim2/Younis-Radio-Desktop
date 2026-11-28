using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace YounisRadioDesktop
{
    public class ReminderItem
    {
        public string type { get; set; } = "quran";
        public string icon { get; set; } = "📖";
        public string tag { get; set; } = "آية قرآنية";
        public string @ref { get; set; } = "";
        public string text { get; set; } = "";
    }

    public class IslandConfig
    {
        public string Dock { get; set; } = "left";
        public double GhostOpacity { get; set; } = 0.26;
        public int IntervalMin { get; set; } = 5;
        public double TopRatio { get; set; } = 0.45;
        public int ReadToday { get; set; } = 0;
        public string ReadDay { get; set; } = DateTime.Now.ToString("yyyy-MM-dd");
    }

    public partial class IslandWindow : Window
    {
        private readonly MainWindow _main;
        private readonly List<ReminderItem> _reminders = new();
        private readonly Random _rand = new();
        private readonly int[] _intervals = { 1, 3, 5, 10, 15, 30 };
        private readonly string _cfgPath;
        private IslandConfig _cfg = new();

        private string _mode = "compact"; // compact | expanded | spiritual
        private bool _settingsOpen;
        private bool _forceClose;
        private bool _isPlaying;
        private bool _isMuted;
        private int _tasbihCount;
        private int _lastSpIndex = -1;
        private ReminderItem? _currentSp;

        private double _targetLeft = -24;
        private double _targetOpacity = 0.26;

        private readonly DispatcherTimer _animTimer;
        private readonly DispatcherTimer _eqTimer;
        private readonly DispatcherTimer _tuckTimer;
        private readonly DispatcherTimer _spHideTimer;
        private readonly DispatcherTimer _spScheduleTimer;

        public IslandWindow(MainWindow main)
        {
            InitializeComponent();
            _main = main;

            string dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "YounisRadioDesktop"
            );
            Directory.CreateDirectory(dataDir);
            _cfgPath = Path.Combine(dataDir, "island-config.json");

            LoadConfigAndReminders();

            _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _animTimer.Tick += (_, _) =>
            {
                double dx = _targetLeft - Left;
                Left = Math.Abs(dx) > 0.7 ? Left + dx * 0.22 : _targetLeft;
                double dOp = _targetOpacity - Opacity;
                Opacity = Math.Abs(dOp) > 0.01 ? Opacity + dOp * 0.18 : _targetOpacity;
            };
            _animTimer.Start();

            _eqTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            _eqTimer.Tick += (_, _) =>
            {
                CompactClock.Text = DateTime.Now.ToString("HH:mm");
                if (_isPlaying && !_isMuted)
                {
                    EqBar1.Height = _rand.Next(4, 15);
                    EqBar2.Height = _rand.Next(5, 15);
                    EqBar3.Height = _rand.Next(4, 15);
                    EqBar4.Height = _rand.Next(4, 15);
                }
                else
                {
                    EqBar1.Height = 5; EqBar2.Height = 8; EqBar3.Height = 6; EqBar4.Height = 5;
                }
            };
            _eqTimer.Start();

            _tuckTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            _tuckTimer.Tick += (_, _) =>
            {
                _tuckTimer.Stop();
                if (!IsMouseOver && _mode == "expanded")
                {
                    _settingsOpen = false;
                    SettingsDrawer.Visibility = Visibility.Collapsed;
                    SetMode("compact");
                }
            };

            _spHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
            _spHideTimer.Tick += (_, _) =>
            {
                _spHideTimer.Stop();
                if (!IsMouseOver && _mode == "spiritual") SetMode("compact");
            };

            _spScheduleTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(Math.Max(1, _cfg.IntervalMin)) };
            _spScheduleTimer.Tick += (_, _) => ShowSpiritualCard(false);
            _spScheduleTimer.Start();

            var welcome = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            welcome.Tick += (_, _) => { welcome.Stop(); ShowSpiritualCard(false); };
            welcome.Start();

            MouseEnter += (_, _) =>
            {
                _tuckTimer.Stop();
                _spHideTimer.Stop();
                if (_mode == "compact") SetMode("expanded");
                else _targetOpacity = 0.98;
            };
            MouseLeave += (_, _) =>
            {
                if (_mode == "expanded") { _tuckTimer.Stop(); _tuckTimer.Start(); }
                else if (_mode == "spiritual") { _spHideTimer.Interval = TimeSpan.FromSeconds(5); _spHideTimer.Stop(); _spHideTimer.Start(); }
            };
            MouseLeftButtonDown += IslandWindow_MouseLeftButtonDown;
            Closing += (_, e) => { if (!_forceClose) { e.Cancel = true; SetMode("compact"); } };

            var wa = SystemParameters.WorkArea;
            Left = _cfg.Dock == "right" ? wa.Right - 28 : wa.Left - 24;
            Opacity = _cfg.GhostOpacity;
            SetMode("compact");
        }

        public void ForceClose()
        {
            _forceClose = true;
            _animTimer.Stop();
            _eqTimer.Stop();
            _spScheduleTimer.Stop();
            Close();
        }

        private void LoadConfigAndReminders()
        {
            if (File.Exists(_cfgPath))
            {
                try
                {
                    var loaded = JsonSerializer.Deserialize<IslandConfig>(File.ReadAllText(_cfgPath));
                    if (loaded != null) _cfg = loaded;
                }
                catch { }
            }
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (_cfg.ReadDay != today) { _cfg.ReadDay = today; _cfg.ReadToday = 0; }

            OpacitySlider.Value = Math.Round(_cfg.GhostOpacity * 100);
            OpacityPctTxt.Text = $"{Math.Round(_cfg.GhostOpacity * 100)}%";
            BtnInterval.Content = $"⏱ ذِكر كل {_cfg.IntervalMin} د";
            BtnSwitchEdge.Content = _cfg.Dock == "right" ? "📌 يمين" : "📌 يسار";
            UpdateStatsLabel();

            string remPath = Path.Combine(AppContext.BaseDirectory, "reminders.json");
            if (File.Exists(remPath))
            {
                try
                {
                    var list = JsonSerializer.Deserialize<List<ReminderItem>>(File.ReadAllText(remPath));
                    if (list != null) _reminders.AddRange(list);
                }
                catch { }
            }
        }

        private void SaveCfg()
        {
            try { File.WriteAllText(_cfgPath, JsonSerializer.Serialize(_cfg)); } catch { }
        }

        private void UpdateStatsLabel()
        {
            StatsLineTxt.Text = $"📿 {_tasbihCount}  •  📖 {_cfg.ReadToday}";
        }

        public void ApplyLiveState(RadioStateDto dto)
        {
            _isPlaying = dto.IsPlaying;
            _isMuted = dto.Muted;
            _tasbihCount = dto.Tasbih;
            StationNameTxt.Text = dto.Name;
            StatusTxt.Text = string.IsNullOrWhiteSpace(dto.Status) ? "متزامن مع البرنامج 🟢" : dto.Status;
            ExpArtEmoji.Text = dto.Emoji;
            CompactEmoji.Text = dto.Emoji;
            BtnPlay.Content = dto.IsPlaying ? "⏸" : "▶";
            BtnMute.Content = dto.Muted ? "🔇" : "🔊";
            UpdateStatsLabel();
        }

        private void SetMode(string newMode)
        {
            _mode = newMode;
            var wa = SystemParameters.WorkArea;
            CompactPill.Visibility = newMode == "compact" ? Visibility.Visible : Visibility.Collapsed;
            ExpandedPanel.Visibility = newMode == "expanded" ? Visibility.Visible : Visibility.Collapsed;
            SpiritualPanel.Visibility = newMode == "spiritual" ? Visibility.Visible : Visibility.Collapsed;

            if (newMode == "compact")
            {
                Width = 54; Height = 112;
                _targetOpacity = _cfg.GhostOpacity;
                if (_cfg.Dock == "right")
                {
                    _targetLeft = wa.Right - 28;
                    CompactPill.CornerRadius = new CornerRadius(18, 0, 0, 18);
                }
                else
                {
                    _targetLeft = wa.Left - 24;
                    CompactPill.CornerRadius = new CornerRadius(0, 18, 18, 0);
                }
            }
            else if (newMode == "expanded")
            {
                Width = 376; Height = _settingsOpen ? 264 : 192;
                _targetOpacity = 0.98;
                _targetLeft = _cfg.Dock == "right" ? wa.Right - Width - 10 : wa.Left + 10;
            }
            else
            {
                Width = 398; Height = 216;
                _targetOpacity = 0.98;
                _targetLeft = _cfg.Dock == "right" ? wa.Right - Width - 10 : wa.Left + 10;
            }

            double topPos = wa.Top + (wa.Height - Height) * _cfg.TopRatio;
            Top = Math.Max(wa.Top + 10, Math.Min(wa.Bottom - Height - 10, topPos));
        }

        private void IslandWindow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is Border or TextBlock)
            {
                try
                {
                    DragMove();
                    var wa = SystemParameters.WorkArea;
                    _cfg.TopRatio = Math.Max(0.02, Math.Min(0.92, (Top - wa.Top) / Math.Max(1, wa.Height - Height)));
                    _cfg.Dock = (Left + Width / 2) > (wa.Left + wa.Width / 2) ? "right" : "left";
                    BtnSwitchEdge.Content = _cfg.Dock == "right" ? "📌 يمين" : "📌 يسار";
                    SaveCfg();
                    SetMode(_mode);
                }
                catch { }
            }
        }

        public void ShowSpiritualNow() => ShowSpiritualCard(true);

        public void ToggleDockEdge()
        {
            _cfg.Dock = _cfg.Dock == "left" ? "right" : "left";
            BtnSwitchEdge.Content = _cfg.Dock == "right" ? "📌 يمين" : "📌 يسار";
            SaveCfg();
            SetMode(_mode);
        }

        private void ShowSpiritualCard(bool force)
        {
            if (!force && _mode == "expanded") return;
            if (_reminders.Count == 0) return;

            int idx = _rand.Next(0, _reminders.Count);
            if (idx == _lastSpIndex && _reminders.Count > 1) idx = (idx + 1) % _reminders.Count;
            _lastSpIndex = idx;
            _currentSp = _reminders[idx];

            SpTagTxt.Text = $"{_currentSp.icon} {_currentSp.tag}";
            SpRefTxt.Text = _currentSp.@ref;
            SpBodyTxt.Text = _currentSp.text;

            _tuckTimer.Stop();
            SetMode("spiritual");
            _spHideTimer.Interval = TimeSpan.FromSeconds(12);
            _spHideTimer.Stop();
            _spHideTimer.Start();
        }

        private void BtnTuckNow_Click(object sender, RoutedEventArgs e) { _settingsOpen = false; SettingsDrawer.Visibility = Visibility.Collapsed; SetMode("compact"); }
        private void BtnPlay_Click(object sender, RoutedEventArgs e) => _main.SendHostCommand("toggle");
        private void BtnPrev_Click(object sender, RoutedEventArgs e) => _main.SendHostCommand("prev");
        private void BtnNext_Click(object sender, RoutedEventArgs e) => _main.SendHostCommand("next");
        private void BtnMute_Click(object sender, RoutedEventArgs e) => _main.SendHostCommand("mute");
        private void BtnTasbih_Click(object sender, RoutedEventArgs e) => _main.SendHostCommand("tasbih");
        private void BtnShowZikr_Click(object sender, RoutedEventArgs e) => ShowSpiritualCard(true);
        private void BtnOpenMain_Click(object sender, RoutedEventArgs e) => ((App)Application.Current).ShowMainWindow();
        private void BtnSwitchEdge_Click(object sender, RoutedEventArgs e) => ToggleDockEdge();

        private void BtnToggleSettings_Click(object sender, RoutedEventArgs e)
        {
            _settingsOpen = !_settingsOpen;
            SettingsDrawer.Visibility = _settingsOpen ? Visibility.Visible : Visibility.Collapsed;
            SetMode("expanded");
        }

        private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsLoaded) return;
            _cfg.GhostOpacity = Math.Round(e.NewValue / 100.0, 2);
            OpacityPctTxt.Text = $"{Math.Round(e.NewValue)}%";
            SaveCfg();
        }

        private void BtnInterval_Click(object sender, RoutedEventArgs e)
        {
            int cur = Array.IndexOf(_intervals, _cfg.IntervalMin);
            _cfg.IntervalMin = _intervals[(cur + 1) % _intervals.Length];
            BtnInterval.Content = $"⏱ ذِكر كل {_cfg.IntervalMin} د";
            _spScheduleTimer.Interval = TimeSpan.FromMinutes(_cfg.IntervalMin);
            SaveCfg();
        }

        private void BtnSpRead_Click(object sender, RoutedEventArgs e)
        {
            _cfg.ReadToday++;
            UpdateStatsLabel();
            SaveCfg();
            _spHideTimer.Stop();
            SetMode("compact");
        }

        private void BtnSpNext_Click(object sender, RoutedEventArgs e) => ShowSpiritualCard(true);

        private void BtnSpCopy_Click(object sender, RoutedEventArgs e)
        {
            if (_currentSp != null)
            {
                try { Clipboard.SetText($"{_currentSp.text} [{_currentSp.@ref}]"); } catch { }
            }
        }

        private void BtnSpClose_Click(object sender, RoutedEventArgs e) { _spHideTimer.Stop(); SetMode("compact"); }
    }
}
