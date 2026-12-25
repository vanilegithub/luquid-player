using Microsoft.UI.Xaml;
using LiquidPlayer.Services;

namespace LiquidPlayer;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        CrashLog.WriteStartupBanner();
        InitializeComponent();
        UnhandledException += (s, e) =>
        {
            CrashLog.Error("Необработанное исключение в интерфейсе (UI-поток).", e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            CrashLog.Error("Необработанное исключение в домене приложения. Программа будет закрыта.", e.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            CrashLog.Error("Не обработанная ошибка фоновой задачи.", e.Exception);
            e.SetObserved();
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            CrashLog.Info("Открываю главное окно.");
            _window = new MainWindow();
            _window.Title = "Liquid Player";
            _window.Activate();
            CrashLog.Info("Главное окно открыто.");
        }
        catch (Exception ex)
        {
            CrashLog.Error("Не удалось открыть главное окно.", ex);
            throw;
        }
    }
}
