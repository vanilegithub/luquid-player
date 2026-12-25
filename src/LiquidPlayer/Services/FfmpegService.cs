using System.Diagnostics;
using System.IO;

namespace LiquidPlayer.Services;

// Обёртка над ffmpeg.exe, поставляемым рядом с приложением.
public static class FfmpegService
{
    public static string ExePath => Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");

    // Кодировщики: CPU (libx264) и NVIDIA (h264_nvenc).
    public static readonly string[] VideoEncoders = { "libx264", "h264_nvenc", "hevc_nvenc", "av1_nvenc" };

    // Аудиокодировщики: AAC (встроенный), Opus и Vorbis (libopus, libvorbis), FLAC и PCM.
    public static readonly string[] AudioEncoders = { "aac", "libopus", "libvorbis", "flac", "pcm_s16le", "alac" };

    // Декодирование: CPU или NVIDIA CUDA (аппаратное ускорение через NVDEC).
    public static readonly string[] DecodeModes = { "cpu", "cuda" };

    public static bool IsNvencAvailable()
    {
        // Пробный кодек: если NVENC недоступен (нет GPU/драйвера), ffmpeg вернёт ошибку.
        return Run("-hide_banner -loglevel error -f lavfi -i color=c=black:s=256x256:d=0.1 -c:v h264_nvenc -f null -", out var code) && code == 0;
    }

    public static Process StartConvert(string input, string output, string encoder, string audioEncoder, string decode, int bitrateKbps)
    {
        var args = new List<string> { "-hide_banner", "-y" };
        if (decode == "cuda") args.AddRange(new[] { "-hwaccel", "cuda" });
        args.AddRange(new[] { "-i", Quote(input), "-c:v", encoder, "-b:v", $"{bitrateKbps}k" });
        if (encoder == "libx264") args.AddRange(new[] { "-preset", "medium" });
        if (encoder == "h264_nvenc") args.AddRange(new[] { "-preset", "p5" });
        args.AddRange(new[] { "-c:a", audioEncoder });
        if (audioEncoder is "aac" or "libopus" or "libvorbis") args.AddRange(new[] { "-b:a", "192k" });
        args.Add(Quote(output));
        return Start(string.Join(' ', args));
    }

    // Запись потока без перекодирования: копируем видео и аудио в контейнер.
    public static Process StartRecord(string url, string output)
    {
        var format = Path.GetExtension(output).Equals(".mkv", StringComparison.OrdinalIgnoreCase) ? "matroska" : "mpegts";
        var args = $"-hide_banner -y -i {Quote(url)} -c copy -f {format} {Quote(output)}";
        return Start(args);
    }

    private static Process Start(string args)
    {
        var psi = new ProcessStartInfo(ExePath, args)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        CrashLog.Info($"Запуск ffmpeg: {args}");
        var process = Process.Start(psi) ?? throw new InvalidOperationException("ffmpeg не запустился");
        // Вывод ffmpeg сохраняем в журнал, чтобы видеть причину ошибок кодирования.
        _ = Task.Run(() =>
        {
            string? line;
            while ((line = process.StandardError.ReadLine()) != null)
                CrashLog.Info("ffmpeg: " + line);
        });
        return process;
    }

    private static bool Run(string args, out int code)
    {
        using var p = Process.Start(new ProcessStartInfo(ExePath, args) { UseShellExecute = false, CreateNoWindow = true });
        if (p == null) { code = -1; return false; }
        p.WaitForExit(15000);
        code = p.ExitCode;
        return true;
    }

    private static string Quote(string s) => "\"" + s.Replace("\"", "\\\"") + "\"";
}
