using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Core;

namespace LiquidPlayer;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        var url = UrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;

        SourceLabel.Text = StreamSource.Detect(uri.Host);
        Player.Source = MediaSource.CreateFromUri(uri);
        Player.MediaPlayer?.Play();
    }
}

public static class StreamSource
{
    // Правила из ТЗ: 3.ntv.ru → iVideo, copellalive.net → Copium, rtbcdn.ru → RUTUBE, остальное → сторонний поток.
    public static string Detect(string host)
    {
        host = host.ToLowerInvariant();
        if (host == "3.ntv.ru") return "iVideo";
        if (host == "copellalive.net" || host.EndsWith(".copellalive.net")) return "Copium";
        if (host == "rtbcdn.ru" || host.EndsWith(".rtbcdn.ru")) return "RUTUBE";
        return "сторонний поток";
    }
}
