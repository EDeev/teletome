using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using Teletome.App.ViewModels;

namespace Teletome.App.Views;

public partial class StatsView : UserControl
{
    public StatsView()
    {
        InitializeComponent();
        // Узкий экран: плавающая кнопка «Фильтры» перекрывала карточки при прокрутке — там она видна только вверху экрана
        Scroll.ScrollChanged += (_, _) => UpdateFilterHost();
        SizeChanged += (_, _) => UpdateFilterHost();
        DataContextChanged += (_, _) =>
        {
            if (watched is not null) watched.PropertyChanged -= OnStats;
            watched = DataContext as StatsViewModel;
            if (watched is not null) watched.PropertyChanged += OnStats;
            UpdateFilterHost();
        };
        CsvButton.Click += async (_, _) => await SaveAsync("csv");
        PngButton.Click += async (_, _) => await SaveAsync("png");
        // щелчок мимо раскрытой карточки фильтров сворачивает её (решение 29); сам щелчок не глотается
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (DataContext is not StatsViewModel { IsFilterOpen: true } vm) return;
            for (var c = e.Source as Visual; c is not null; c = c.GetVisualParent())
                if (ReferenceEquals(c, FilterCard)) return;
            vm.IsFilterOpen = false;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    StatsViewModel? watched;

    void OnStats(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StatsViewModel.IsFilterOpen)) UpdateFilterHost();
    }

    void UpdateFilterHost()
    {
        var narrow = Bounds.Width < 640;
        FilterHost.IsVisible = !narrow || Scroll.Offset.Y < 24 || DataContext is StatsViewModel { IsFilterOpen: true };
    }

    /* Сохранить статистику: CSV — таблица «раздел,ключ,значение», картинка — 16:9 со сводкой и главными карточками */
    async Task SaveAsync(string kind)
    {
        if (DataContext is not StatsViewModel vm || vm.Stats is null || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanSave: true } sp) return;
        var file = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = kind == "csv" ? "Сохранить статистику (CSV)" : "Сохранить статистику картинкой",
            SuggestedFileName = vm.FileStem + "." + kind,
            DefaultExtension = kind,
            FileTypeChoices = [kind == "csv" ? new FilePickerFileType("CSV") { Patterns = ["*.csv"] } : new FilePickerFileType("PNG") { Patterns = ["*.png"] }],
            SuggestedStartLocation = await Services.TopLevelPlatform.StartFolderAsync(sp, App.Main?.Platform.SaveFolder),
        });
        if (file is null) return;
        await using var stream = await file.OpenWriteAsync();
        if (kind == "csv")
        {
            await using var w = new StreamWriter(stream, new System.Text.UTF8Encoding(true));
            await w.WriteAsync(vm.ToCsv());
            return;
        }
        // Картинка 16:9: шапка, сводка и шесть главных карточек (StatsPoster)
        StatsPoster.Save(this, Board, vm, stream);
    }
}

public partial class StatsView
{
    /* Для снимков без окна выбора файла: картинка 16:9 в поток */
    public void SavePoster(Stream stream) { if (DataContext is StatsViewModel { Stats: not null } vm) StatsPoster.Save(this, Board, vm, stream); }
}
