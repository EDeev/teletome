using Avalonia;

namespace Teletome.App.Desktop;

sealed class Program
{
    /* Teletome.Desktop [<папка|архив.zip> …] — открыть экспорт сразу; несколько путей — один чат из нескольких экспортов */
    [STAThread]
    public static void Main(string[] args)
    {
        App.StartPaths = args.Where(a => !a.StartsWith('-')).ToList();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
