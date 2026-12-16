using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Teletome.App.Services;
using Teletome.App.ViewModels;
using Teletome.App.Views;

namespace Teletome.App;

public partial class App : Application
{
    /* Пути из командной строки (Teletome.Desktop <папка> [<папка>…]) — открыть сразу после запуска */
    public static IReadOnlyList<string> StartPaths { get; set; } = [];

    /* Где хранить настройки — снаружи, чтобы снимки экрана и тесты не трогали настройки пользователя */
    public static SettingsStore Store { get; set; } = SettingsStore.ForCurrentUser();

    public static MainViewModel? Main { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
#endif
    }

    public override void OnFrameworkInitializationCompleted()
    {
        TopLevel? top = null;
        var main = new MainViewModel(Store, new TopLevelPlatform(() => top));
        Main = main;
        ApplyTheme(main.Settings.Theme);
        ApplyDisplay(main.Settings);
        SettingsViewModel.ThemeChanged += ApplyTheme;
        SettingsViewModel.DisplayChanged += ApplyDisplay;

        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                var window = new MainWindow { DataContext = main };
                top = window;
                desktop.MainWindow = window;
                window.Activated += (_, _) => main.RefreshLibrary();   // второе окно могло изменить список чатов
                desktop.ShutdownRequested += (_, _) => main.SaveAll();
                // Самопроверка вёрстки: TELETOME_SNAPSHOT=<файл.png> — снимок окна через 6 с (в настоящей сессии, с её масштабом)
                if (Environment.GetEnvironmentVariable("TELETOME_SNAPSHOT") is { Length: > 0 } shot)
                    window.Opened += async (_, _) =>
                    {
                        await Task.Delay(6000);
                        var scale = window.RenderScaling;
                        var size = new PixelSize((int)(window.Bounds.Width * scale), (int)(window.Bounds.Height * scale));
                        using var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
                        bmp.Render(window);
                        bmp.Save(shot, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
                    };
                break;
            case IActivityApplicationLifetime activity:
                activity.MainViewFactory = () =>
                {
                    var view = new MainView { DataContext = main };
                    view.AttachedToVisualTree += (_, _) => top = TopLevel.GetTopLevel(view);
                    return view;
                };
                break;
            case ISingleViewApplicationLifetime single:
                var v = new MainView { DataContext = main };
                v.AttachedToVisualTree += (_, _) => top = TopLevel.GetTopLevel(v);
                single.MainView = v;
                break;
        }
        base.OnFrameworkInitializationCompleted();
        _ = OpenAtStartAsync(main);
    }

    static async Task OpenAtStartAsync(MainViewModel main)
    {
        if (StartPaths.Count > 0) await main.OpenPathsAsync(StartPaths);
        else if (main.Settings.OpenLast && main.LastChat is { } last && last.Paths.All(Teletome.Core.ChatLoader.CanOpen))
            await main.OpenPathsAsync(last.Paths, last.AnchorMessageId);
    }

    /* Размер текста ленты и узор фона — ресурсами: экраны берут их через DynamicResource и меняются сразу */
    public static void ApplyDisplay(AppSettings s)
    {
        if (Current is not { } app) return;
        var k = s.TextScale / 100.0;
        app.Resources["FeedFontSize"] = 15 * k;
        app.Resources["FeedLineHeight"] = 20.5 * k;
        app.Resources["WallPattern"] = s.Wallpaper;
        app.Resources["Zoom"] = s.Zoom / 100.0;
        Controls.RichText.ShowSpoilers = s.ShowSpoilers;
    }

    public static void ApplyTheme(ThemeMode mode)
    {
        if (Current is { } app)
            app.RequestedThemeVariant = mode switch { ThemeMode.Light => ThemeVariant.Light, ThemeMode.Dark => ThemeVariant.Dark, _ => ThemeVariant.Default };
    }
}
