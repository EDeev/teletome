using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Teletome.App.Controls;
using Teletome.App.ViewModels;

namespace Teletome.App.Views;

public partial class MainView : UserControl
{
    const double PhoneWidth = 720, InfoWidth = 1080;
    MainViewModel? vm;

    public MainView()
    {
        InitializeComponent();
        Chat.Back.Click += (_, _) => { if (vm is not null) vm.Current = null; };
        Chat.Info.Click += (_, _) => { if (vm is null) return; if (IsPhone) vm.PhoneTab = 4; else vm.ToggleInfoCommand.Execute(null); };
        Chat.MoreAction += what =>
        {
            if (vm is null) return;
            switch (what)
            {
                case "info": vm.PhoneTab = 4; break;
                case "close": vm.CloseChatCommand.Execute(null); break;
                case "copy": vm.SaveCopyCommand.Execute(null); break;
                default: vm.MenuCommand.Execute(what); break;   // статистика, выгрузка, сессия, тема, настройки, справка — как в боковом меню
            }
        };
        Middle.Children.Remove(PhoneWelcome);
        PhoneWelcome.IsVisible = true;
        PhoneStart.SetPhone(PhoneWelcome);
        Info.Close.Click += (_, _) => vm?.ToggleInfoCommand.Execute(null);
        PhoneInfo.Close.Click += (_, _) => { if (vm is not null) vm.PhoneTab = 0; };
        Info.Add.Click += (_, _) => vm?.AddExportCommand.Execute(null);
        PhoneInfo.Add.Click += (_, _) => vm?.AddExportCommand.Execute(null);
        SizeChanged += (_, _) => Layout();
        SettingsViewModel.DisplayChanged += _ => ApplyZoom();
        // средняя кнопка мыши по открытому чату в списке закрывает его, как вкладку в браузере
        AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Middle || vm is null) return;
            for (var c = e.Source as Control; c is not null; c = c.Parent as Control)
                if (c is Button { DataContext: SideRow { IsOpen: true } item }) { vm.CloseChatCommand.Execute(item); e.Handled = true; return; }
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        // Ctrl + колёсико — масштаб интерфейса
        AddHandler(PointerWheelChangedEvent, (_, e) =>
        {
            if (vm is null || !(e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)) || e.Delta.Y == 0) return;
            vm.SettingsPage.StepZoom(e.Delta.Y > 0 ? 1 : -1);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DragOverEvent, (_, e) => { DropHint.IsVisible = Paths(e).Count > 0; e.DragEffects = DropHint.IsVisible ? DragDropEffects.Copy : DragDropEffects.None; });
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => DropHint.IsVisible = false);
        AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            DropHint.IsVisible = false;
            if (vm is not null && Paths(e) is { Count: > 0 } paths) await vm.OpenPathsAsync(paths);
        });
    }

    /* Перетащили папки или архивы: несколько — один чат из нескольких выгрузок */
    static IReadOnlyList<string> Paths(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles() is { } items ? items.Select(i => i.TryGetLocalPath()).OfType<string>().ToList() : [];

    void CloseMenu(object? sender, PointerPressedEventArgs e) { if (vm is not null) vm.IsMenuOpen = false; }

    /* Системная кнопка «Назад» на Android: закрывает то, что открыто сверху (как Esc), потом раздел, потом чат.
       Без обработчика Android закрывал приложение с любого экрана вместе с открытым чатом */
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is { } top) top.BackRequested += OnBackRequested;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is { } top) top.BackRequested -= OnBackRequested;
        base.OnDetachedFromVisualTree(e);
    }

    void OnBackRequested(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => e.Handled = vm is not null && Back(vm);

    /* Открытые всплывающие окна (меню ⋮, меню сообщения): «Назад» на Android до них само не доходит, а в дереве окна
       их не найти — они живут отдельно, поэтому учитываются по смене Popup.IsOpen */
    static readonly HashSet<Avalonia.Controls.Primitives.Popup> openPopups = [];

    static MainView() => Avalonia.Controls.Primitives.Popup.IsOpenProperty.Changed.AddClassHandler<Avalonia.Controls.Primitives.Popup>((p, _) =>
    {
        if (p.IsOpen) openPopups.Add(p); else openPopups.Remove(p);
    });

    static bool CloseMenus()
    {
        var open = openPopups.ToList();
        foreach (var p in open) p.Close();
        return open.Count > 0;
    }

    bool Back(MainViewModel m)
    {
        if (TouchSelection.Close()) return true;   // выделенный пальцем текст снимается первым
        if (CloseMenus()) return true;   // открытое меню ⋮ или меню сообщения — первым, а не чат под ним
        var chat = m.Current;
        var phone = IsPhone;
        // Раздел телефона («Медиа», «Участники», «Информация») закрывается раньше того, что осталось в ленте за ним:
        // иначе Escape молча сбросил бы скрытый поиск, а раздел остался бы на экране
        var overlay = m.IsMenuOpen || m.MergeQuestion is not null || m.OpenQuestion is not null || m.Unpacked is not null || m.IsLoading || m.Look is not null || m.Sidebar.Move is not null || m.IsHelpOpen || m.IsSettingsOpen
                      || chat is { Viewer: not null } or { Video: not null };
        if (!overlay && m.IsFavoritesOpen) return m.Escape();
        if (!overlay && phone && chat is not null && m.PhoneTab is 1 or 2 or 4)
        {
            if (chat.Info.Tab != 0) chat.Info.Tab = 0;   // раздел или карточка участника — к обзору
            else m.PhoneTab = 0;
            return true;
        }
        if (m.Escape()) return true;
        if (chat is null) return false;   // стартовый экран: «Назад» выходит из приложения, как обычно
        // Широкая раскладка (планшет): вложенный раздел «Информации» справа — к её обзору
        if (!phone && m.IsInfoOpen && chat.Info.Tab != 0) { chat.Info.Tab = 0; return true; }
        if (!phone && !Device.IsTouch) return false;   // мышь с кнопкой «назад» на компьютере чат не закрывает
        if (m.PhoneTab != 0) { m.PhoneTab = 0; return true; }
        m.Current = null;   // из ленты — к списку чатов
        return true;
    }

    double zoom = 1;

    /* Ширина в единицах интерфейса: при масштабе 125 % окну 1280 точек достаётся 1024 — раскладка как у узкого окна */
    double Width1 => Bounds.Width / zoom;
    bool IsPhone => Width1 < PhoneWidth;

    void ApplyZoom()
    {
        var z = vm is null ? 1 : vm.Settings.Zoom / 100.0;
        if (Math.Abs(z - zoom) < 0.001 && ZoomBox.LayoutTransform is not null) return;
        zoom = z;
        ZoomBox.LayoutTransform = new ScaleTransform(z, z);
        Layout();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (vm is not null) vm.PropertyChanged -= OnVm;
        vm = DataContext as MainViewModel;
        if (vm is not null) { vm.PropertyChanged += OnVm; vm.Sidebar.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(SidebarViewModel.IsEmpty)) PhoneStart.UpdatePhone(); }; PhoneStart.UpdatePhone(); }
        Watch(vm?.Current);
        ApplyZoom();
        Layout();
    }

    ChatViewModel? watched;

    /* Статистика открыта — «Информация» прячется: экрану статистики нужна ширина, а сведения о чате в ней и так есть */
    void Watch(ChatViewModel? chat)
    {
        if (watched is not null) watched.PropertyChanged -= OnChat;
        watched = chat;
        if (watched is not null) watched.PropertyChanged += OnChat;
    }

    void OnChat(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChatViewModel.IsStatsOpen) or nameof(ChatViewModel.Viewer) or nameof(ChatViewModel.Video)) Layout();
    }

    void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Current)) Watch(vm?.Current);
        if (e.PropertyName is nameof(MainViewModel.Current) or nameof(MainViewModel.IsInfoOpen) or nameof(MainViewModel.PhoneTab) or nameof(MainViewModel.HasChat)
            or nameof(MainViewModel.IsSideCollapsed) or nameof(MainViewModel.IsFavoritesOpen)) Layout();
    }

    /* Раскладка по ширине: телефон — одна колонка; окно — список слева, «Информация» справа, если хватает места */
    void Layout()
    {
        if (vm is null) return;
        var phone = IsPhone;
        var favorites = vm.IsFavoritesOpen;
        var hasChat = vm.Current is not null && !favorites;
        ChatArea.IsVisible = hasChat;
        FavoritesPage.IsVisible = favorites;
        FavoritesPage.IsPhone = phone;
        var w = Width1;
        // список свёрнут кнопкой или сам, когда при крупном масштабе на него не хватает ширины
        var mini = !phone && (vm.IsSideCollapsed || w < 900);
        Side.IsVisible = !phone && !mini;
        SideMini.IsVisible = mini;
        Columns.ColumnDefinitions[0].Width = phone ? new GridLength(0) : mini ? new GridLength(72) : new GridLength(w < 1100 ? 280 : 320);
        InfoColumn.IsVisible = !phone && hasChat && vm.IsInfoOpen && vm.Current is { IsStatsOpen: false } && w >= InfoWidth;
        Chat.Back.IsVisible = phone;
        Chat.IsPhone = phone;
        // Нижние вкладки прячутся у экранов со своим крестиком: «Информация» из меню ⋮, просмотр фото и видео
        PhoneNav.IsVisible = phone && hasChat && vm.PhoneTab != 4 && vm.Current is { Viewer: null, Video: null };
        PhoneStart.IsVisible = phone && !hasChat && !favorites;
        EmptyScroll.IsVisible = EmptyWall.IsVisible = !phone && !hasChat && !favorites;
        // телефон: 1 — «Медиа», 2 — «Участники», 4 — «Информация» целиком (из меню ⋮)
        var showInfo = phone && hasChat && vm.PhoneTab is 1 or 2 or 4;
        PhoneInfo.IsVisible = showInfo;
        PhoneInfo.PhoneMode = showInfo && vm.PhoneTab is 1 or 2 ? vm.PhoneTab : 0;
        Chat.IsVisible = !showInfo;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (vm is null || e.Handled) return;
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
        var chat = vm.Current;
        switch (e.Key)
        {
            case Key.F1: vm.OpenHelpCommand.Execute(null); break;
            case Key.OemPlus or Key.Add when ctrl: vm.SettingsPage.StepZoom(1); break;
            case Key.OemMinus or Key.Subtract when ctrl: vm.SettingsPage.StepZoom(-1); break;
            case Key.D0 or Key.NumPad0 when ctrl: vm.SettingsPage.StepZoom(0); break;
            case Key.Escape: if (!SideList.CancelDrag() && !TouchSelection.Close() && !vm.Escape()) return; break;
            case Key.O when ctrl && e.KeyModifiers.HasFlag(KeyModifiers.Shift): vm.OpenSessionCommand.Execute(null); break;
            case Key.O when ctrl: vm.OpenFolderCommand.Execute(null); break;
            case Key.S when ctrl: vm.SaveSessionCommand.Execute(null); break;
            case Key.D when ctrl && chat is not null && !vm.IsFavoritesOpen: chat.FavoriteCommand.Execute(null); break;
            case Key.B when ctrl: vm.IsFavoritesOpen = !vm.IsFavoritesOpen; break;
            case Key.F when ctrl && chat is not null: chat.Search.OpenCommand.Execute(null); break;
            case Key.G when ctrl && chat is not null: chat.Calendar.OpenCommand.Execute(null); break;
            case Key.I when ctrl: vm.ToggleInfoCommand.Execute(null); break;
            case Key.Home when ctrl && chat is not null: chat.GoToStartCommand.Execute(null); break;
            case Key.End when ctrl && chat is not null: chat.GoToEndCommand.Execute(null); break;
            case Key.Left when e.KeyModifiers.HasFlag(KeyModifiers.Alt) && chat is not null: chat.GoBackCommand.Execute(null); break;
            case Key.Left when chat?.Viewer is { } v1: v1.PreviousCommand.Execute(null); break;
            case Key.Right when chat?.Viewer is { } v2: v2.NextCommand.Execute(null); break;
            case >= Key.D1 and <= Key.D7 when ctrl && chat is not null:
                if (IsPhone) vm.PhoneTab = 1;   // раньше раздела: смена вкладки открывает её с начала
                chat.Info.Tab = e.Key - Key.D1 + 1;
                vm.IsInfoOpen = true;
                break;
            default: return;
        }
        e.Handled = true;
    }
}

/* Устройство: на телефоне нет клавиатуры и мыши — подсказки про Ctrl и F1 там не показываются */
public static class Device
{
    public static bool IsTouch { get; } = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
    public static bool HasKeyboard => !IsTouch;
}

/* Справка F1: клавиши и команды */
public sealed record HelpKey(string What, string Keys);

public static class Help
{
    public static IReadOnlyList<HelpKey> Keys { get; } =
    [
        new("Открыть папку выгрузки", "Ctrl+O"), new("Поиск по чату", "Ctrl+F"),
        new("Перейти к дате", "Ctrl+G"), new("Следующее / предыдущее совпадение", "Enter / ⇧Enter"),
        new("Назад по переходам", "Alt+←"), new("Начало / конец чата", "Ctrl+Home / End"),
        new("Медиа: фото … опросы", "Ctrl+1…7"), new("Информация о чате", "Ctrl+I"),
        new("Сообщение в избранное", "Ctrl+D"), new("Открыть избранное", "Ctrl+B"), new("Переименовать папку", "F2"), new("Сохранить сессию", "Ctrl+S"), new("Открыть сессию", "Ctrl+Shift+O"),
        new("Фото: предыдущее / следующее", "← / →"), new("Закрыть окно, поиск, просмотр", "Esc"),
        new("Справка", "F1"),
    ];

    /* Телефон: что где находится */
    public static IReadOnlyList<HelpKey> Phone { get; } =
    [
        new("Поиск по чату", "лупа в шапке чата; фильтры по автору, периоду и виду сообщений под строкой поиска"),
        new("Перейти к дате", "кнопка календаря справа от шкалы по неделям; нажатие на столбик шкалы переходит к этой неделе"),
        new("Медиа, участники, статистика", "вкладки внизу экрана"),
        new("Информация о чате, копия, сессия, закрыть чат", "меню ⋮ в шапке чата"),
        new("Папки, свой вид, убрать чат", "нажмите и подержите чат или папку в списке"),
        new("В избранное", "подержите сообщение, затем «Ещё»"),
        new("Исходное сообщение", "нажмите на цитату в ответе"),
        new("Назад", "системная кнопка закрывает поиск, просмотр и разделы, потом возвращает к списку чатов"),
    ];

    /* Команды строками «команда — что делает»: выравнивание пробелами разъезжается, если в шрифте нет кириллицы нужной ширины */
    public static IReadOnlyList<HelpKey> Cli { get; } =
    [
        new("открыть выгрузку в окне", "teletome <папка | архив .zip или .7z>"),
        new("кратко о чате, статистика, участники", "teletome info | stats | members <папка>"),
        new("поиск с фильтрами", "teletome search <папка> \"текст\" --from Анна --since 2026-10-01 --type photo"),
        new("первый день месяца с сообщениями", "teletome day <папка> 2026-10"),
        new("склейка нескольких выгрузок", "teletome sources <папка> --add <ещё выгрузка>"),
        new("выгрузка в CSV, Markdown или JSON", "teletome export <папка> --format csv|md|json --out файл"),
        new("все команды и опции", "teletome --help"),
    ];

    public static string Version => $"Teletome {typeof(Help).Assembly.GetName().Version?.ToString(3)} · неофициальное приложение Telegram";

    public static string About =>
        $"Teletome {typeof(Help).Assembly.GetName().Version?.ToString(3)} — навигатор по экспортам чатов Telegram Desktop (result.json). " +
        "Работает без сети и без аккаунта; неофициальное приложение Telegram.";
}
