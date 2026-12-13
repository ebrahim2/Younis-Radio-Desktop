using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace YounisRadioDesktop;

public partial class IslandWindow : Window
{
    public event Action<string>? CommandRequested;
    public event Action? RestoreRequested;

    public IslandWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = (area.Width - Width) / 2.0 + area.Left;
            Top = area.Top + 10;
        };
    }

    public void UpdateState(string title, string sub, bool isPlaying)
    {
        Dispatcher.Invoke(() =>
        {
            TitleText.Text = string.IsNullOrWhiteSpace(title) ? "يونس راديو v14.3" : title;
            SubText.Text = string.IsNullOrWhiteSpace(sub) ? (isPlaying ? "يبث الآن" : "متوقف مؤقتاً") : sub;
            PlayBtn.Content = isPlaying ? "⏸" : "▶";
        });
    }

    public void ApplyTheme(string cardHex, string accentHex, string textHex, bool isLight = false)
    {
        Dispatcher.Invoke(() =>
        {
            try
            {
                var bg = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(cardHex);
                bg.A = 238;
                var acc = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accentHex);
                var txt = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(textHex);
                var secBg = isLight
                    ? System.Windows.Media.Color.FromArgb(26, 0, 0, 0)
                    : System.Windows.Media.Color.FromArgb(38, 255, 255, 255);
                var playFg = isLight
                    ? System.Windows.Media.Colors.White
                    : System.Windows.Media.Color.FromRgb(4, 27, 30);

                IslandBorder.Background = new SolidColorBrush(bg);
                IslandBorder.BorderBrush = new SolidColorBrush(acc);
                TitleText.Foreground = new SolidColorBrush(txt);
                SubText.Foreground = new SolidColorBrush(acc);

                var secBrush = new SolidColorBrush(secBg);
                var txtBrush = new SolidColorBrush(txt);
                PrevBtn.Background = secBrush; PrevBtn.Foreground = txtBrush;
                NextBtn.Background = secBrush; NextBtn.Foreground = txtBrush;
                RestoreBtn.Background = secBrush; RestoreBtn.Foreground = txtBrush;

                PlayBtn.Background = new SolidColorBrush(acc);
                PlayBtn.Foreground = new SolidColorBrush(playFg);
            }
            catch { }
        });
    }

    private void IslandBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) RestoreRequested?.Invoke();
        else try { DragMove(); } catch { }
    }

    private void PrevBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("prev");
    private void PlayBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("toggle");
    private void NextBtn_Click(object sender, RoutedEventArgs e) => CommandRequested?.Invoke("next");
    private void RestoreBtn_Click(object sender, RoutedEventArgs e) => RestoreRequested?.Invoke();
}
