using System.IO;
using Microsoft.UI.Xaml;

namespace LiquidPlayer;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        UnhandledException += (s, e) =>
        {
            Log("UnhandledException: " + e.Exception);
            e.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Log("OnLaunched start");
            _window = new MainWindow();
            _window.Title = "Liquid Player";
            _window.Activate();
            Log("Window activated");
        }
        catch (Exception ex)
        {
            Log("OnLaunched failed: " + ex);
            throw;
        }
    }

    public static void Log(string message)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiquidPlayer");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"), $"{DateTime.Now:O} {message}{Environment.NewLine}");
        }
        catch
        {
            // журнал не должен ломать запуск
        }
    }
}
