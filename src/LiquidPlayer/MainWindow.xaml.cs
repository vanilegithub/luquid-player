using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.System;
using LiquidPlayer.Services;

namespace LiquidPlayer;

public sealed partial class MainWindow : Window
{
    private readonly ObservableCollection<string> _playlist = new();
    private readonly ObservableCollection<string> _history = new();
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;
    private Process? _convert;
    private Process? _record;
    private int _current = -1;
    private bool _seeking;

    public MainWindow()
    {
        InitializeComponent();
        CrashLog.Info("Инициализация интерфейса выполнена.");

        PlaylistView.ItemsSource = _playlist;
        HistoryView.ItemsSource = _history;
        EncoderBox.ItemsSource = FfmpegService.VideoEncoders;
        EncoderBox.SelectedIndex = 0;
        AudioEncoderBox.ItemsSource = FfmpegService.AudioEncoders;
        AudioEncoderBox.SelectedIndex = 0;
        DecodeBox.ItemsSource = new[] { "CPU", "NVIDIA CUDA" };
        DecodeBox.SelectedIndex = 0;
        SpeedBox.ItemsSource = new[] { "0.5x", "0.75x", "1x", "1.25x", "1.5x", "2x" };
        SpeedBox.SelectedIndex = 2;

        Player.MediaPlayer.Volume = VolumeSlider.Value / 100.0;
        Player.MediaPlayer.MediaEnded += (_, _) => DispatcherQueue.TryEnqueue(OnNextInternal);
        Player.MediaPlayer.MediaFailed += (_, args) => DispatcherQueue.TryEnqueue(() =>
        {
            var message = $"Ошибка воспроизведения: {args.Error}. {args.ErrorMessage}";
            StatusLabel.Text = message;
            CrashLog.Error(message);
        });
        Player.MediaPlayer.MediaOpened += (_, _) => DispatcherQueue.TryEnqueue(OnMediaOpened);

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(250);
        _timer.Tick += (_, _) => UpdateTimeline();
        _timer.Start();

        LoadHistory();
        var startupOpen = CommandLine.ParseOpen(Environment.GetCommandLineArgs());
        Root.Loaded += (_, _) =>
        {
            Root.Focus(FocusState.Programmatic);
            if (startupOpen != null)
            {
                CrashLog.Info($"Открытие из командной строки: {startupOpen}");
                AddToPlaylist(startupOpen);
                PlayIndex(_playlist.Count - 1);
            }
        };

        // Проверка NVENC в фоне, чтобы не задерживать показ окна.
        _ = Task.Run(() =>
        {
            var ok = FfmpegService.IsNvencAvailable();
            CrashLog.Info($"Проверка NVENC: {(ok ? "доступен" : "недоступен")}.");
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!ok) ConvertStatus.Text = "NVENC недоступен, используйте libx264.";
            });
        });
    }

    // ---- Разделы ----
    private void OnShowPlayer(object sender, RoutedEventArgs e) => Show(PlayerPanel);
    private void OnShowConvert(object sender, RoutedEventArgs e) => Show(ConvertPanel);
    private void OnShowRecord(object sender, RoutedEventArgs e) => Show(RecordPanel);
    private void OnShowHistory(object sender, RoutedEventArgs e) => Show(HistoryPanel);

    private void OnOpenLog(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(CrashLog.Directory);
        if (!File.Exists(CrashLog.FilePath)) File.WriteAllText(CrashLog.FilePath, "");
        Process.Start(new ProcessStartInfo(CrashLog.FilePath) { UseShellExecute = true });
    }

    private void Show(UIElement panel)
    {
        PlayerPanel.Visibility = panel == PlayerPanel ? Visibility.Visible : Visibility.Collapsed;
        ConvertPanel.Visibility = panel == ConvertPanel ? Visibility.Visible : Visibility.Collapsed;
        RecordPanel.Visibility = panel == RecordPanel ? Visibility.Visible : Visibility.Collapsed;
        HistoryPanel.Visibility = panel == HistoryPanel ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- Открытие и список воспроизведения ----
    private void OnOpen(object sender, RoutedEventArgs e)
    {
        var text = UrlBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        AddToPlaylist(text);
        PlayIndex(_playlist.Count - 1);
    }

    private void AddToPlaylist(string source)
    {
        _playlist.Add(source);
        AddToHistory(source);
        CrashLog.Info($"Добавлено в список: {source}");
    }

    private async void OnPickFile(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker
        {
            SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.VideosLibrary,
        };
        picker.FileTypeFilter.Add(".mp4");
        picker.FileTypeFilter.Add(".mkv");
        picker.FileTypeFilter.Add(".mov");
        picker.FileTypeFilter.Add(".flv");
        picker.FileTypeFilter.Add(".ts");
        picker.FileTypeFilter.Add(".webm");
        picker.FileTypeFilter.Add(".mp3");
        picker.FileTypeFilter.Add(".flac");
        picker.FileTypeFilter.Add(".ogg");
        picker.FileTypeFilter.Add(".opus");
        picker.FileTypeFilter.Add(".wav");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file == null) return;
        AddToPlaylist(file.Path);
        PlayIndex(_playlist.Count - 1);
    }

    private void PlayIndex(int index)
    {
        if (index < 0 || index >= _playlist.Count) return;
        _current = index;
        PlaylistView.SelectedIndex = index;
        var source = _playlist[index];
        AudioTracksView.Items.Clear();

        if (Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            SourceLabel.Text = StreamSource.Detect(uri.Host);
            Player.Source = MediaSource.CreateFromUri(uri);
        }
        else
        {
            SourceLabel.Text = "Локальный файл";
            Player.Source = MediaSource.CreateFromUri(new Uri(source));
        }
        Player.MediaPlayer.Play();
        PlayPauseButton.Content = "⏸";
        StatusLabel.Text = "Воспроизведение";
        CrashLog.Info($"Воспроизведение: {source} (источник: {SourceLabel.Text})");
    }

    private void OnMediaOpened()
    {
        var item = Player.MediaPlayer.Source as MediaPlaybackItem;
        if (item == null) return;
        AudioTracksView.Items.Clear();
        foreach (var track in item.AudioTracks)
            AudioTracksView.Items.Add($"{track.Label} ({track.Language})");
        CrashLog.Info($"Открыто. Аудиодорожек: {item.AudioTracks.Count}.");
    }

    private void OnPlaylistDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        PlayIndex(PlaylistView.SelectedIndex);
    }

    private void OnRemoveFromPlaylist(object sender, RoutedEventArgs e)
    {
        var index = PlaylistView.SelectedIndex;
        if (index < 0) return;
        _playlist.RemoveAt(index);
        if (_current == index) { Player.MediaPlayer.Pause(); _current = -1; }
        CrashLog.Info($"Удалено из списка: индекс {index}.");
    }

    private void OnClearPlaylist(object sender, RoutedEventArgs e)
    {
        _playlist.Clear();
        Player.MediaPlayer.Pause();
        _current = -1;
        CrashLog.Info("Список воспроизведения очищен.");
    }

    private void OnPrev(object sender, RoutedEventArgs e) => PlayIndex(Math.Max(0, _current - 1));
    private void OnNext(object sender, RoutedEventArgs e) => OnNextInternal();
    private void OnNextInternal()
    {
        if (_current + 1 < _playlist.Count) PlayIndex(_current + 1);
        else StatusLabel.Text = "Конец списка";
    }

    // ---- Транспорт ----
    private void OnPlayPause(object sender, RoutedEventArgs e)
    {
        var mp = Player.MediaPlayer;
        if (mp.PlaybackSession.PlaybackState == MediaPlaybackState.Playing)
        {
            mp.Pause();
            PlayPauseButton.Content = "▶";
        }
        else
        {
            mp.Play();
            PlayPauseButton.Content = "⏸";
        }
    }

    private void OnSeekChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_seeking) return;
        var session = Player.MediaPlayer.PlaybackSession;
        if (session.NaturalDuration.TotalSeconds <= 0) return;
        session.Position = TimeSpan.FromSeconds(e.NewValue);
    }

    private void OnVolumeChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        Player.MediaPlayer.Volume = e.NewValue / 100.0;
    }

    private void OnSpeedChanged(object sender, SelectionChangedEventArgs e)
    {
        var rates = new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 };
        var idx = SpeedBox.SelectedIndex;
        if (idx < 0) return;
        Player.MediaPlayer.PlaybackSession.PlaybackRate = rates[idx];
        CrashLog.Info($"Скорость: {rates[idx]}x");
    }

    private void UpdateTimeline()
    {
        var session = Player.MediaPlayer.PlaybackSession;
        var duration = session.NaturalDuration;
        if (duration.TotalSeconds <= 0)
        {
            TimeLabel.Text = FormatTime(session.Position) + " / прямой эфир";
            return;
        }
        _seeking = true;
        SeekSlider.Maximum = duration.TotalSeconds;
        SeekSlider.Value = session.Position.TotalSeconds;
        _seeking = false;
        TimeLabel.Text = $"{FormatTime(session.Position)} / {FormatTime(duration)}";
    }

    private static string FormatTime(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");

    // ---- Горячие клавиши ----
    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var mp = Player.MediaPlayer;
        var session = mp.PlaybackSession;
        switch (e.Key)
        {
            case VirtualKey.Space: OnPlayPause(sender, e); e.Handled = true; break;
            case VirtualKey.Left: session.Position = session.Position - TimeSpan.FromSeconds(10); e.Handled = true; break;
            case VirtualKey.Right: session.Position = session.Position + TimeSpan.FromSeconds(10); e.Handled = true; break;
            case VirtualKey.Up: VolumeSlider.Value = Math.Min(100, VolumeSlider.Value + 5); e.Handled = true; break;
            case VirtualKey.Down: VolumeSlider.Value = Math.Max(0, VolumeSlider.Value - 5); e.Handled = true; break;
            case VirtualKey.M: mp.IsMuted = !mp.IsMuted; e.Handled = true; break;
            case VirtualKey.N: OnNextInternal(); e.Handled = true; break;
            case VirtualKey.P: OnPrev(sender, e); e.Handled = true; break;
        }
    }

    // ---- История (JSON в %LOCALAPPDATA%\LiquidPlayer\history.json) ----
    private static string HistoryFile => Path.Combine(CrashLog.Directory, "history.json");

    private void AddToHistory(string source)
    {
        if (_history.Contains(source)) _history.Remove(source);
        _history.Insert(0, source);
        while (_history.Count > 50) _history.RemoveAt(_history.Count - 1);
        try
        {
            Directory.CreateDirectory(CrashLog.Directory);
            File.WriteAllText(HistoryFile, JsonSerializer.Serialize(_history));
        }
        catch (Exception ex) { CrashLog.Error("Не удалось сохранить историю.", ex); }
    }

    private void LoadHistory()
    {
        try
        {
            if (!File.Exists(HistoryFile)) return;
            var items = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(HistoryFile));
            if (items != null) foreach (var s in items) _history.Add(s);
        }
        catch (Exception ex) { CrashLog.Error("Не удалось прочитать историю.", ex); }
    }

    private void OnHistoryDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (HistoryView.SelectedItem is not string s) return;
        AddToPlaylist(s);
        PlayIndex(_playlist.Count - 1);
        Show(PlayerPanel);
    }

    // ---- Конвертация и запись ----
    private void OnConvertStart(object sender, RoutedEventArgs e)
    {
        if (_convert is { HasExited: false }) return;
        var encoder = (string)EncoderBox.SelectedItem;
        var audio = (string)AudioEncoderBox.SelectedItem;
        var decode = DecodeBox.SelectedIndex == 1 ? "cuda" : "cpu";
        var bitrate = (int)BitrateBox.Value;
        try
        {
            _convert = FfmpegService.StartConvert(ConvertInput.Text.Trim(), ConvertOutput.Text.Trim(), encoder, audio, decode, bitrate);
            ConvertStatus.Text = $"Конвертация: видео {encoder}, аудио {audio}, декодирование {decode}.";
            CrashLog.Info($"Запущена конвертация: видео {encoder}, аудио {audio}, декодирование {decode}, битрейт {bitrate} кбит/с.");
            _convert.EnableRaisingEvents = true;
            _convert.Exited += (_, _) => DispatcherQueue.TryEnqueue(() =>
            {
                ConvertStatus.Text = $"Конвертация завершена, код {_convert?.ExitCode}.";
                CrashLog.Info($"Конвертация завершена, код {_convert?.ExitCode}.");
            });
        }
        catch (Exception ex)
        {
            ConvertStatus.Text = "Не удалось запустить конвертацию. См. журнал.";
            CrashLog.Error("Не удалось запустить конвертацию.", ex);
        }
    }

    private void OnConvertStop(object sender, RoutedEventArgs e) => StopProcess(_convert, ConvertStatus, "конвертация");

    private void OnRecordStart(object sender, RoutedEventArgs e)
    {
        if (_record is { HasExited: false }) return;
        try
        {
            _record = FfmpegService.StartRecord(RecordUrl.Text.Trim(), RecordOutput.Text.Trim());
            RecordStatus.Text = "Запись идёт. Нажмите «Остановить», чтобы сохранить файл.";
            CrashLog.Info($"Запущена запись: {RecordUrl.Text.Trim()} → {RecordOutput.Text.Trim()}");
            _record.EnableRaisingEvents = true;
            _record.Exited += (_, _) => DispatcherQueue.TryEnqueue(() =>
            {
                RecordStatus.Text = "Запись остановлена.";
                CrashLog.Info("Запись остановлена.");
            });
        }
        catch (Exception ex)
        {
            RecordStatus.Text = "Не удалось начать запись. См. журнал.";
            CrashLog.Error("Не удалось начать запись.", ex);
        }
    }

    private void OnRecordStop(object sender, RoutedEventArgs e) => StopProcess(_record, RecordStatus, "запись");

    // ffmpeg завершает запись корректно, если получить 'q' на stdin.
    private static void StopProcess(Process? p, TextBlock status, string what)
    {
        if (p is { HasExited: false })
        {
            try
            {
                p.StandardInput.WriteLine("q");
                p.StandardInput.Flush();
                status.Text = "Остановка…";
                CrashLog.Info($"Отправлен сигнал остановки: {what}.");
            }
            catch (Exception ex)
            {
                CrashLog.Error($"Не удалось остановить: {what}.", ex);
            }
        }
    }
}

// Разбор командной строки: -open "путь или ссылка" [-open ...]. Открывает первый источник.
public static class CommandLine
{
    public static string? ParseOpen(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals("-open", StringComparison.OrdinalIgnoreCase) ||
                args[i].Equals("--open", StringComparison.OrdinalIgnoreCase))
            {
                var value = args[i + 1].Trim();
                if (value.Length > 0) return value;
            }
        }
        return null;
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
