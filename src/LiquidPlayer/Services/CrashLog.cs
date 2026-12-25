using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace LiquidPlayer.Services;

// Журнал на русском языке: %LOCALAPPDATA%\LiquidPlayer\crash.log.
// Пишет запуск, версии среды, действия пользователя (открытие, конвертация, запись)
// и подробные данные о любом необработанном исключении.
public static class CrashLog
{
    private static readonly object Gate = new();

    public static string Directory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiquidPlayer");

    public static string FilePath => Path.Combine(Directory, "crash.log");

    public static void Info(string message) => Write("ИНФО", message);
    public static void Warn(string message) => Write("ПРЕДУПРЕЖДЕНИЕ", message);

    public static void Error(string message, Exception? ex = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine(message);
        if (ex != null) AppendException(sb, ex, "  ");
        Write("ОШИБКА", sb.ToString().TrimEnd());
    }

    public static void WriteStartupBanner()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Запуск Liquid Player ===");
        sb.AppendLine($"Версия приложения: {typeof(CrashLog).Assembly.GetName().Version}");
        sb.AppendLine($"Операционная система: {RuntimeInformation.OSDescription}");
        sb.AppendLine($"Архитектура процесса: {RuntimeInformation.ProcessArchitecture}");
        sb.AppendLine($"Среда выполнения .NET: {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Каталог приложения: {AppContext.BaseDirectory}");
        sb.AppendLine($"Файл ffmpeg.exe на месте: {File.Exists(Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe"))}");
        sb.AppendLine($"Процессоров: {Environment.ProcessorCount}");
        sb.AppendLine($"Журнал: {FilePath}");
        Write("ИНФО", sb.ToString().TrimEnd());
    }

    public static void AppendException(StringBuilder sb, Exception ex, string indent)
    {
        sb.AppendLine($"{indent}Тип исключения: {ex.GetType().FullName}");
        sb.AppendLine($"{indent}Сообщение: {ex.Message}");
        sb.AppendLine($"{indent}HRESULT: 0x{ex.HResult:X8}");
        if (ex.Data.Count > 0)
            foreach (var key in ex.Data.Keys)
                sb.AppendLine($"{indent}Данные [{key}]: {ex.Data[key]}");
        sb.AppendLine($"{indent}Стек вызовов:");
        foreach (var line in (ex.StackTrace ?? "(нет данных)").Split('\n'))
            sb.AppendLine($"{indent}  {line.TrimEnd()}");
        if (ex.InnerException != null)
        {
            sb.AppendLine($"{indent}Внутреннее исключение:");
            AppendException(sb, ex.InnerException, indent + "  ");
        }
    }

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(FilePath, line, Encoding.UTF8);
            }
        }
        catch
        {
            // Журнал не должен мешать работе приложения.
        }
    }
}
