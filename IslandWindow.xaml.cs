using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using Clipboard = System.Windows.Clipboard;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace YounisRadioDesktop;

public partial class IslandWindow : Window
{
    public event Action<string, object?>? CommandRequested;
    public event Action? RestoreRequested;

    private bool _isExpanded = false;
    private bool _isAlertVisible = false;
    private bool _isSpiritualVisible = false;
    private bool _isTucked = false;
    private bool _isPlaying = false;
    private bool _suppressVolEvent = false;
    private int _dockMode = 0; // 0=Top, 1=Bottom, 2=Right, 3=Left
    private int _spIndex = 0;
    private int _tasbihLocal = 0;
    private int _eqTick = 0;
    private bool _currentIsLight = false;

    private readonly DispatcherTimer _stealthTimer;
    private readonly DispatcherTimer _alertTimer;
    private readonly DispatcherTimer _spiritualLoopTimer;
    private readonly DispatcherTimer _spiritualHideTimer;
    private readonly DispatcherTimer _eqAnimTimer;

    private static readonly (string Badge, string Ref, string Text)[] SpiritualPool =
    {
        ("📖 آية قرآنية", "سورة الرعد • ٢٨", "﴿أَلَا بِذِكْرِ اللَّهِ تَطْمَئِنُّ الْقُلُوبُ﴾"),
        ("🤲 دعاء نبوي", "صحيح مسلم", "اللَّهُمَّ إِنِّي أَسْأَلُكَ الْهُدَى وَالتُّقَى وَالْعَفَافَ وَالْغِنَى"),
        ("✨ ذِكرٌ وثواب", "متفق عليه", "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ، سُبْحَانَ اللَّهِ الْعَظِيمِ"),
        ("📖 آية قرآنية", "سورة الشرح • ٥-٦", "﴿فَإِنَّ مَعَ الْعُسْرِ يُسْرًا ۝ إِنَّ مَعَ الْعُسْرِ يُسْرًا﴾"),
        ("🤲 دعاء جامع", "صحيح البخاري", "رَبَّنَا آتِنَا فِي الدُّنْيَا حَسَنَةً وَفِي الْآخِرَةِ حَسَنَةً وَقِنَا عَذَابَ النَّارِ"),
        ("✨ ذِكرٌ وثواب", "صحيح مسلم", "لَا حَوْلَ وَلَا قُوَّةَ إِلَّا بِاللَّهِ — كَنْزٌ مِنْ كُنُوزِ الْجَنَّةِ"),
        ("📖 آية قرآنية", "سورة الطلاق • ٣", "﴿وَمَن يَتَوَكَّلْ عَلَى اللَّهِ فَهُوَ حَسْبُهُ﴾"),
        ("🤲 استغفار", "سيد الاستغفار", "أَسْتَغْفِرُ اللَّهَ الْعَظِيمَ الَّذِي لَا إِلَهَ إِلَّا هُوَ الْحَيَّ الْقَيُّومَ وَأَتُوبُ إِلَيْهِ"),
        ("✨ صلاة على النبي", "صحيح مسلم", "اللَّهُمَّ صَلِّ وَسَلِّمْ وَبَارِكْ عَلَى نَبِيِّنَا مُحَمَّدٍ ﷺ"),
        ("📖 آية قرآنية", "سورة البقرة • ١٥٢", "﴿فَاذْكُرُونِي أَذْكُرْكُمْ وَاشْكُرُوا لِي وَلَا تَكْفُرُونِ﴾")
    };

    private static readonly Geometry PlayGeo = Geometry.Parse("M 0,0 L 11,6.5 L 0,13 Z");
    private static readonly Geometry PauseGeo = Geometry.Parse("M 0,0 L 3.5,0 L 3.5,12 L 0,12 Z M 6.5,0 L 10,0 L 10,12 L 6.5,12 Z");

    public IslandWindow()
    {
        InitializeComponent();

        _stealthTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        _stealthTimer.Tick += (_, _) =>
        {
            _stealthTimer.Stop();
            if (!_isExpanded && !_isAlertVisible && !_isSpiritualVisible && !IsMouseOver)
                SetTucked(true, animate: true);
        };

        _alertTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        _alertTimer.Tick += (_, _) => { _alertTimer.Stop(); CloseAlert(); };

        _spiritualHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(16) };
        _spiritualHideTimer.Tick += (_, _) => { _spiritualHideTimer.Stop(); CloseSpiritual(); };

        _spiritualLoopTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(12) };
        _spiritualLoopTimer.Tick += (_, _) =>
        {
            if (IsVisible && !_isExpanded && !_isAlertVisible)
                ShowSpiritualReminder();
        };
        _spiritualLoopTimer.Start();

        _eqAnimTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(135) };
        _eqAnimTimer.Tick += (_, _) => AnimateEqualizerBars();
        _eqAnimTimer.Start();

        Loaded += (_, _) =>
        {
            ApplyDockCornerStyle();
            PositionByDock(tucked: false, animate: false);
            _stealthTimer.Start();
        };
        SizeChanged += (_, _) =>
        {
            if (IsLoaded) PositionByDock(tucked: _isTucked, animate: false);
        };
    }

    private void AnimateEqualizerBars()
    {
        if (!IsVisible || CompactView.Visibility != Visibility.Visible) return;
        if (!_isPlaying)
        {
            EqBar1.Height = 4; EqBar2.Height = 6; EqBar3.Height = 4; EqBar4.Height = 5;
            return;
        }
        _eqTick++;
        EqBar1.Height = 4 + Math.Abs(Math.Sin(_eqTick * 0.72)) * 11;
        EqBar2.Height = 5 + Math.Abs(Math.Sin(_eqTick * 0.95 + 1.1)) * 11;
        EqBar3.Height = 4 + Math.Abs(Math.Sin(_eqTick * 0.84 + 2.3)) * 11;
        EqBar4.Height = 5 + Math.Abs(Math.Sin(_eqTick * 1.12 + 0.6)) * 10;
    }

    private void ApplyDockCornerStyle()
    {
        IslandBorder.CornerRadius = (_dockMode % 4) switch
        {
            0 => new CornerRadius(0, 0, 24, 24),   // Top edge flush
            1 => new CornerRadius(24, 24, 0, 0),   // Bottom edge flush
            2 => new CornerRadius(24, 0, 0, 24),   // Right edge flush
            _ => new CornerRadius(0, 24, 24, 0)    // Left edge flush
        };
    }

    private void AnimateWindowProp(DependencyProperty prop, double target, int durationMs = 280)
    {
        var cur = (double)GetValue(prop);
        if (double.IsNaN(cur)) { SetValue(prop, target); return; }
        var anim = new DoubleAnimation
        {
            From = cur,
            To = target,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        anim.Completed += (_, _) =>
        {
            BeginAnimation(prop, null);
            SetValue(prop, target);
        };
        BeginAnimation(prop, anim);
    }

    private void SetTucked(bool tuck, bool animate)
    {
        _isTucked = tuck;
        PositionByDock(tuck, animate);
        double targetOp = tuck ? 0.38 : 1.0;
        if (animate) AnimateWindowProp(OpacityProperty, targetOp, 260);
        else { BeginAnimation(OpacityProperty, null); Opacity = targetOp; }
    }

    private void PositionByDock(bool tucked, bool animate)
    {
        UpdateLayout();
        var area = SystemParameters.WorkArea;
        var w = ActualWidth > 0 ? ActualWidth : 260;
        var h = ActualHeight > 0 ? ActualHeight : 54;
        const double lip = 14.0;

        double targetLeft;
        double targetTop;
        switch (_dockMode % 4)
        {
            case 0: // Top Center (tucks upward into top edge)
                targetLeft = area.Left + (area.Width - w) / 2.0;
                targetTop = tucked ? (area.Top - h + lip) : area.Top;
                break;
            case 1: // Bottom Center (tucks downward into bottom edge)
                targetLeft = area.Left + (area.Width - w) / 2.0;
                targetTop = tucked ? (area.Bottom - lip) : (area.Bottom - h);
                break;
            case 2: // Right Center (tucks into right edge)
                targetLeft = tucked ? (area.Right - lip) : (area.Right - w);
                targetTop = area.Top + (area.Height - h) / 2.0;
                break;
            default: // Left Center (tucks into left edge)
                targetLeft = tucked ? (area.Left - w + lip) : area.Left;
                targetTop = area.Top + (area.Height - h) / 2.0;
                break;
        }

        if (animate)
        {
            AnimateWindowProp(LeftProperty, targetLeft, 280);
            AnimateWindowProp(TopProperty, targetTop, 280);
        }
        else
        {
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);
            Left = targetLeft;
            Top = targetTop;
        }
    }

    private void SyncViewVisibility()
    {
        CompactView.Visibility = (!_isExpanded && !_isAlertVisible && !_isSpiritualVisible) ? Visibility.Visible : Visibility.Collapsed;
        AlertView.Visibility = _isAlertVisible ? Visibility.Visible : Visibility.Collapsed;
        SpiritualView.Visibility = (!_isAlertVisible && _isSpiritualVisible) ? Visibility.Visible : Visibility.Collapsed;
        ExpandedView.Visibility = (!_isAlertVisible && !_isSpiritualVisible && _isExpanded) ? Visibility.Visible : Visibility.Collapsed;

        SetTucked(false, animate: true);
        if (CompactView.Visibility == Visibility.Visible) _stealthTimer.Start();
        else _stealthTimer.Stop();
    }

    public void UpdateFullState(string title, string sub, bool isPlaying, int volume, bool muted,
        string prayerBadge, string sleepRem, int tasbihCount, List<(string Id, string Name)>? favs)
    {
        Dispatcher.Invoke(() =>
        {
            _isPlaying = isPlaying;
            var safeTitle = string.IsNullOrWhiteSpace(title) ? "يونس راديو v14.6" : title;
            var safeSub = string.IsNullOrWhiteSpace(sub) ? (isPlaying ? "يبث الآن" : "متوقف مؤقتاً") : sub;

            TitleText.Text = safeTitle;
            SubText.Text = string.IsNullOrWhiteSpace(prayerBadge) ? safeSub : $"{safeSub} • {prayerBadge}";
            CompactTitle.Text = safeTitle;
            CompactPrayer.Text = string.IsNullOrWhiteSpace(prayerBadge) ? safeSub : prayerBadge;

            var geo = isPlaying ? PauseGeo : PlayGeo;
            PlayIcon.Data = geo;
            CompactPlayIcon.Data = geo;

            _suppressVolEvent = true;
            VolSlider.Value = Math.Clamp(volume, 0, 100);
            VolPctText.Text = muted ? "كتم" : $"{Math.Clamp(volume, 0, 100)}%";
            _suppressVolEvent = false;

            SleepToolBtn.Content = string.IsNullOrWhiteSpace(sleepRem) ? "⏱️ نوم" : $"⏱️ {sleepRem}";
            if (tasbihCount > _tasbihLocal) _tasbihLocal = tasbihCount;
            TasbihToolBtn.Content = $"📿 {_tasbihLocal}";

            if (favs != null && favs.Count > 0)
            {
                FavsWrap.Children.Clear();
                var chipBg = new SolidColorBrush(_currentIsLight ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255));
                var chipFg = (SolidColorBrush)TitleText.Foreground;
                var chipBd = new SolidColorBrush(_currentIsLight ? Color.FromArgb(45, 0, 0, 0) : Color.FromArgb(48, 255, 255, 255));
                foreach (var f in favs)
                {
                    var shortName = f.Name.Length > 18 ? f.Name[..17] + "…" : f.Name;
                    var b = new Button
                    {
                        Style = (Style)FindResource("ChipBtn"),
                        Content = shortName,
                        Background = chipBg,
                        Foreground = chipFg,
                        BorderBrush = chipBd,
                        Tag = f.Id
                    };
                    b.Click += (s, _) =>
                    {
                        if (s is Button btn && btn.Tag is string sid)
                            CommandRequested?.Invoke("playStationById", sid);
                    };
                    FavsWrap.Children.Add(b);
                }
            }
        });
    }

    public void ShowAlert(string tag, string message)
    {
        Dispatcher.Invoke(() =>
        {
            AlertTag.Text = string.IsNullOrWhiteSpace(tag) ? "🔔 تنبيه يونس راديو" : tag;
            AlertMsg.Text = message;
            _isAlertVisible = true;
            if (!IsVisible) Show();
            Topmost = true;
            SyncViewVisibility();
            _alertTimer.Stop();
            _alertTimer.Start();
        });
    }

    private void CloseAlert()
    {
        _isAlertVisible = false;
        SyncViewVisibility();
    }

    public void ShowSpiritualReminder()
    {
        Dispatcher.Invoke(() =>
        {
            var item = SpiritualPool[_spIndex % SpiritualPool.Length];
            _spIndex = (_spIndex + 1) % SpiritualPool.Length;
            SpBadge.Text = item.Badge;
            SpRef.Text = item.Ref;
            SpText.Text = item.Text;
            _isSpiritualVisible = true;
            SyncViewVisibility();
            _spiritualHideTimer.Stop();
            _spiritualHideTimer.Start();
        });
    }

    private void CloseSpiritual()
    {
        _isSpiritualVisible = false;
        _spiritualHideTimer.Stop();
        SyncViewVisibility();
    }

    public void ApplyTheme(string cardHex, string accentHex, string textHex, bool isLight = false)
    {
        Dispatcher.Invoke(() =>
        {
            try
            {
                _currentIsLight = isLight;
                var bg = (Color)ColorConverter.ConvertFromString(cardHex);
                bg.A = 240;
                var acc = (Color)ColorConverter.ConvertFromString(accentHex);
                var txt = (Color)ColorConverter.ConvertFromString(textHex);
                var secBg = isLight ? Color.FromArgb(24, 0, 0, 0) : Color.FromArgb(34, 255, 255, 255);
                var playFg = isLight ? Colors.White : Color.FromRgb(4, 27, 30);

                var accBrush = new SolidColorBrush(acc);
                var txtBrush = new SolidColorBrush(txt);
                var secBrush = new SolidColorBrush(secBg);
                var playFgBrush = new SolidColorBrush(playFg);

                IslandBorder.Background = new SolidColorBrush(Color.FromArgb(245, 5, 7, 10));
                IslandBorder.BorderBrush = accBrush;

                TitleText.Foreground = txtBrush;
                CompactTitle.Foreground = txtBrush;
                AlertMsg.Foreground = txtBrush;
                SpText.Foreground = txtBrush;

                SubText.Foreground = accBrush;
                CompactPrayer.Foreground = accBrush;
                VolPctText.Foreground = accBrush;

                EqBar1.Background = accBrush;
                EqBar2.Background = accBrush;
                EqBar3.Background = accBrush;
                EqBar4.Background = accBrush;
                if (NotchProgressFill != null) NotchProgressFill.Background = accBrush;

                PlayBtn.Background = accBrush;
                PlayIcon.Fill = playFgBrush;
                CompactPlayBtn.Background = accBrush;
                CompactPlayIcon.Fill = playFgBrush;
                SpReadBtn.Background = accBrush;
                SpReadBtn.Foreground = playFgBrush;

                PrevBtn.Background = secBrush; PrevIcon.Fill = txtBrush;
                NextBtn.Background = secBrush; NextIcon.Fill = txtBrush;
                MuteBtn.Background = secBrush; MuteIcon.Fill = txtBrush; MuteIcon.Stroke = txtBrush;
                RestoreBtn.Background = secBrush; RestoreIcon.Stroke = txtBrush;
                CollapseBtn.Background = secBrush; CollapseIcon.Stroke = txtBrush;
                CompactExpandBtn.Background = secBrush; CompactExpandIcon.Stroke = txtBrush;
                DockBtn.Background = secBrush; DockBtn.Foreground = txtBrush;
                ShowZikrBtn.Background = secBrush;
                AlertCloseBtn.Background = secBrush; AlertCloseBtn.Foreground = txtBrush;

                foreach (var tool in new[] { RainToolBtn, SleepToolBtn, RecToolBtn, TasbihToolBtn, SpNextBtn, SpCopyBtn, SpCloseBtn })
                {
                    tool.Background = secBrush;
                    tool.Foreground = txtBrush;
                }
            }
            catch { }
        });
    }


    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var cur = (int)Math.Round(VolSlider.Value);
        var next = Math.Clamp(cur + (e.Delta > 0 ? 5 : -5), 0, 100);
        _suppressVolEvent = true;
        VolSlider.Value = next;
        VolPctText.Text = $"{next}%";
        _suppressVolEvent = false;
        if (NotchProgressFill != null) NotchProgressFill.Width = Math.Max(16, (next / 100.0) * 210);
        CommandRequested?.Invoke("setVolume", next);
        e.Handled = true;
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        _stealthTimer.Stop();
        if (_isTucked) SetTucked(false, animate: true);
        else AnimateWindowProp(OpacityProperty, 1.0, 180);
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isExpanded && !_isAlertVisible && !_isSpiritualVisible)
            _stealthTimer.Start();
    }

    private void IslandBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) RestoreRequested?.Invoke();
        else try { DragMove(); } catch { }
    }

    private void ToggleExpand_Click(object sender, RoutedEventArgs e)
    {
        _isExpanded = !_isExpanded;
        _isAlertVisible = false;
        _isSpiritualVisible = false;
        SyncViewVisibility();
    }

    private void CycleDock_Click(object sender, RoutedEventArgs e)
    {
        _dockMode = (_dockMode + 1) % 4;
        ApplyDockCornerStyle();
        PositionByDock(tucked: false, animate: true);
    }

    private void PrevBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("prev", null);
    private void PlayBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("toggle", null);
    private void NextBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("next", null);
    private void MuteBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("mute", null);
    private void RestoreBtn_Click(object sender, RoutedEventArgs e) => RestoreRequested?.Invoke();
    private void RainBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("setAmbient", null);
    private void SleepBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("cycleSleep", null);
    private void RecBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("toggleRecord", null);
    private void TasbihBtn_Click(object sender, RoutedEventArgs e)
    {
        _tasbihLocal++;
        TasbihToolBtn.Content = $"📿 {_tasbihLocal}";
        CommandRequested?.Invoke("tasbih", null);
    }

    private void VolSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressVolEvent || VolPctText == null) return;
        var v = (int)Math.Round(e.NewValue);
        VolPctText.Text = $"{v}%";
        CommandRequested?.Invoke("setVolume", v);
    }

    private void ShowZikrNow_Click(object sender, RoutedEventArgs e)
    {
        _isExpanded = false;
        ShowSpiritualReminder();
    }
    private void SpNext_Click(object sender, RoutedEventArgs e) => ShowSpiritualReminder();
    private void SpRead_Click(object sender, RoutedEventArgs e) => CloseSpiritual();
    private void SpCopy_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText($"{SpText.Text}\n— {SpRef.Text} (يونس راديو)"); } catch { }
        CloseSpiritual();
    }
    private void CloseSpiritual_Click(object sender, RoutedEventArgs e) => CloseSpiritual();
    private void CloseAlert_Click(object sender, RoutedEventArgs e) => CloseAlert();
}
