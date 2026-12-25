using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Core;
using LiquidPlayer.Services;

namespace LiquidPlayer;

public sealed partial class MainWindow : Window
{
    private Process? _convert;
    private Process? _record;

    public MainWindow()
    {
        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            App.Log("InitializeComponent: " + ex);
            throw;
        }
        EncoderBox.ItemsSource = FfmpegService.VideoEncoders;
        EncoderBox.SelectedIndex = 0;
        DecodeBox.ItemsSource = new[] { "CPU", "NVIDIA CUDA" };
        DecodeBox.SelectedIndex = 0;
        // Проверка NVENC в фоне, чтобы не задерживать показ окна.
        _ = Task.Run(() =>
        {
            var ok = FfmpegService.IsNvencAvailable();
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!ok) ConvertStatus.Text = "NVENC недоступен, используется libx264.";
            });
        });
    }

    private void OnShowPlayer(object sender, RoutedEventArgs e) => Show(PlayerPanel);
    private void OnShowConvert(object sender, RoutedEventArgs e) => Show(ConvertPanel);
    private void OnShowRecord(object sender, RoutedEventArgs e) => Show(RecordPanel);

    private void Show(UIElement panel)
    {
        PlayerPanel.Visibility = panel == PlayerPanel ? Visibility.Visible : Visibility.Collapsed;
        ConvertPanel.Visibility = panel == ConvertPanel ? Visibility.Visible : Visibility.Collapsed;
        RecordPanel.Visibility = panel == RecordPanel ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        var url = UrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;

        SourceLabel.Text = StreamSource.Detect(uri.Host);
        Player.Source = MediaSource.CreateFromUri(uri);
        Player.MediaPlayer?.Play();
    }

    private void OnConvertStart(object sender, RoutedEventArgs e)
    {
        if (_convert is { HasExited: false }) return;
        var encoder = (string)EncoderBox.SelectedItem;
        var decode = DecodeBox.SelectedIndex == 1 ? "cuda" : "cpu";
        var bitrate = (int)BitrateBox.Value;
        _convert = FfmpegService.StartConvert(ConvertInput.Text.Trim(), ConvertOutput.Text.Trim(), encoder, decode, bitrate);
        ConvertStatus.Text = $"Конвертация запущена ({encoder}, декодирование: {decode}).";
        _convert.Exited += (_, _) => DispatcherQueue.TryEnqueue(() => ConvertStatus.Text = $"Конвертация завершена, код {_convert?.ExitCode}.");
        _convert.EnableRaisingEvents = true;
    }

    private void OnConvertStop(object sender, RoutedEventArgs e)
    {
        StopProcess(_convert, ConvertStatus);
    }

    private void OnRecordStart(object sender, RoutedEventArgs e)
    {
        if (_record is { HasExited: false }) return;
        _record = FfmpegService.StartRecord(RecordUrl.Text.Trim(), RecordOutput.Text.Trim());
        RecordStatus.Text = "Запись идёт. Нажмите «Остановить», чтобы сохранить файл.";
        _record.EnableRaisingEvents = true;
        _record.Exited += (_, _) => DispatcherQueue.TryEnqueue(() => RecordStatus.Text = "Запись остановлена.");
    }

    private void OnRecordStop(object sender, RoutedEventArgs e)
    {
        StopProcess(_record, RecordStatus);
    }

    // ffmpeg завершает запись корректно, если получить 'q' на stdin.
    private static void StopProcess(Process? p, TextBlock status)
    {
        if (p is { HasExited: false })
        {
            p.StandardInput.WriteLine("q");
            p.StandardInput.Flush();
            status.Text = "Остановка…";
        }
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
