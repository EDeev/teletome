using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Teletome.App.Controls;
using Teletome.App.ViewModels;

namespace Teletome.App.Views;

public partial class ChatView : UserControl
{
    ChatViewModel? vm;
    bool scrolling;
    /* Лента только что получила другой чат: строки ещё не разложены, а прокрутка стоит там, где была в прежнем чате.
       ScrollIntoView в таком состоянии заставляет виртуализацию создать строки для огромной части ленты (на чате в 77 тысяч
       сообщений память росла на 150 МБ в секунду, пока не кончалась) — прокручиваем только после первой раскладки */
    bool fresh;

    public ChatView()
    {
        InitializeComponent();
        // Человек начал листать сам - доводку перехода бросаем
        foreach (var ev in new Avalonia.Interactivity.RoutedEvent[] { PointerWheelChangedEvent, PointerPressedEvent, KeyDownEvent })
            Feed.AddHandler(ev, (EventHandler<Avalonia.Interactivity.RoutedEventArgs>)((_, _) => { target = -1; scrollJob++; scrolling = false; }), Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        Feed.AddHandler(ContextRequestedEvent, BeforeMenu, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Feed.TemplateApplied += (_, _) =>
        {
            if (Feed.Scroll is ScrollViewer sv) sv.ScrollChanged += (_, e) => { KeepTarget(e); TrackVisible(); };
        };
        SearchBox.KeyDown += (_, e) =>
        {
            if (vm is null || e.Key != Key.Enter) return;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) vm.Search.PreviousCommand.Execute(null); else vm.Search.NextCommand.Execute(null);
            e.Handled = true;
        };
    }

    // ---- меню сообщения ----

    static MessageItem? Item(object? sender) => (sender as Control)?.DataContext as MessageItem;
    void CopyText(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ClipText.Copy(this, Item(sender)?.VisibleText);
    void CopySelected(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ClipText.Copy(this, Item(sender)?.SelectedText);
    void CopyLink(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ClipText.Copy(this, Item(sender)?.PressedLink);
    void CopyExtra(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ClipText.Copy(this, Item(sender)?.CopyExtra);

    /* Перед открытием меню: выделен ли текст под указателем и не ссылка ли это - от этого зависят пункты меню */
    void BeforeMenu(object? sender, ContextRequestedEventArgs e)
    {
        var text = (e.Source as Visual)?.FindAncestorOfType<RichText>(includeSelf: true);
        // Вложения внутри пузыря (фото, файл, опрос) имеют свои данные, поэтому сообщение ищется выше по дереву
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { DataContext: MessageItem item } row) return;
        item.VisibleText = row.GetVisualDescendants().OfType<RichText>().FirstOrDefault()?.VisibleText;
        (item.SelectedText, item.PressedLink) = text is not null && e.TryGetPosition(text, out var p) ? text.At(p) : (null, null);
        if (text is not null) text.KeepSelection = item.SelectedText is not null;
    }

    /* Пункт меню ⋮ на телефоне: что выбрали (Tag пункта) — выполняет оболочка */
    public event Action<string>? MoreAction;
    void More(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { if ((sender as MenuItem)?.Tag is string what) MoreAction?.Invoke(what); }

    /* Телефон: в шапке поиск, календарь и ⋮; статистика и «Информация» — в меню */
    public bool IsPhone { set { MoreButton.IsVisible = value; StatsButton.IsVisible = InfoButton.IsVisible = !value; } }

    /* Кнопки шапки, которые ведёт оболочка: «назад» (телефон) и «Информация» */
    public Button Back => BackButton;
    public Button Info => InfoButton;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (vm is not null) { vm.PropertyChanged -= OnVm; vm.Search.PropertyChanged -= OnSearch; }
        vm = DataContext as ChatViewModel;
        (target, scrolling) = (-1, false);
        scrollJob++;
        fresh = true;
        if (Feed.Scroll is ScrollViewer sv) sv.Offset = default;   // положение в прежнем чате к новому не относится
        if (vm is null) return;
        vm.PropertyChanged += OnVm;
        vm.Search.PropertyChanged += OnSearch;
        // после первой раскладки нового чата лента снова отслеживает видимое сообщение, даже если переход к нему не просили
        var opened = vm;
        Dispatcher.UIThread.Post(() => { if (vm == opened) fresh = false; }, DispatcherPriority.Background);
        if (vm.ScrollTarget >= 0) ScrollTo(vm.ScrollTarget);
    }

    void OnSearch(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SearchViewModel.IsOpen) && vm?.Search.IsOpen == true) Dispatcher.UIThread.Post(() => SearchBox.Focus());
    }

    void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChatViewModel.ScrollTarget) && vm!.ScrollTarget >= 0) ScrollTo(vm.ScrollTarget);
    }

    /* Прокрутить к строке и поставить её ближе к середине экрана; виртуализация сначала создаёт строку (ScrollIntoView),
       потом выравниваем по её настоящему положению */
    void ScrollTo(int row) { if (row >= 0) ScrollTo(row, ++scrollJob, 0); }

    void ScrollTo(int row, int job, int attempt)
    {
        // Лента только что получила новый чат — строки появятся после раскладки; Background идёт после неё
        if (fresh || row >= Feed.ItemCount || Feed.Scroll is null)
        {
            if (attempt < 20) Dispatcher.UIThread.Post(() =>
            {
                if (job != scrollJob) return;   // пока ждали, открыли другой чат, попросили другой переход или начали листать
                fresh = false;
                ScrollTo(row, job, attempt + 1);
            }, DispatcherPriority.Background);
            return;
        }
        scrolling = true;
        (target, corrections) = (row, 0);
        Align(row, job, 8);
    }

    int scrollJob;   // новый переход отменяет доводку прежнего
    int target = -1, corrections;   // строка, к которой перешли; -1 - дальше человек листает сам

    /* После перехода виртуализация ещё раз пересчитывает общую высоту и может сама перескочить на другие строки. Пока человек
       не начал листать, возвращаем ленту к цели; число поправок ограничено, чтобы не спорить с ней вечно */
    void KeepTarget(ScrollChangedEventArgs e)
    {
        if (target < 0 || scrolling || fresh || Math.Abs(e.ExtentDelta.Y) < 1 || target >= Feed.ItemCount || corrections >= 12) return;
        corrections++;
        scrolling = true;
        Align(target, ++scrollJob, 8);
    }

    /* Высота строк, которых ещё не было на экране, - догадка виртуализации, поэтому первый прыжок попадает приблизительно (канал
       с большими фото открывался не на последнем посте). Появились настоящие строки - место уточняется, пока не совпадёт */
    void Align(int row, int job, int tries)
    {
        if (job != scrollJob || row >= Feed.ItemCount) return;
        if (Feed.ContainerFromIndex(row) is null) Feed.ScrollIntoView(row);
        Dispatcher.UIThread.Post(() =>
        {
            if (job != scrollJob) return;
            var off = true;
            if (Feed.ContainerFromIndex(row) is Control c && Feed.Scroll is ScrollViewer sv && c.TranslatePoint(new Point(0, 0), sv) is { } p)
            {
                var y = sv.Offset.Y + p.Y - sv.Viewport.Height / 2 + c.Bounds.Height / 2;
                // Последнее — к самому низу, как открывается Telegram. Считаем от самой строки: общая высота (Extent) тоже догадка
                if (row == Feed.ItemCount - 1) y = sv.Offset.Y + p.Y + c.Bounds.Height + Feed.Padding.Bottom - sv.Viewport.Height;
                y = Math.Clamp(y, 0, Math.Max(0, sv.Extent.Height - sv.Viewport.Height));
                off = Math.Abs(y - sv.Offset.Y) > 1;
                if (off) sv.Offset = new Vector(0, y);
            }
            if (off && tries > 0) { Align(row, job, tries - 1); return; }
            scrolling = false;
            TrackVisible();
        }, DispatcherPriority.Loaded);
    }

    /* Какое сообщение сейчас посередине — для шкалы, месяца и места в сессии */
    void TrackVisible()
    {
        if (vm is null || Feed.Scroll is not ScrollViewer sv) return;
        DownButton.IsVisible = sv.Offset.Y < sv.Extent.Height - sv.Viewport.Height - 200;
        if (scrolling || fresh) return;   // пока лента не разложена, в ней ещё строки прежнего чата
        var mid = sv.Viewport.Height / 2;
        PictureVm? auto = null;
        var bestDist = double.MaxValue;
        foreach (var c in Feed.GetRealizedContainers())
        {
            if (c.TranslatePoint(new Point(0, 0), sv) is not { } p) continue;
            // кружок или GIF, видимый целиком, ближе всех к середине — играет сам
            if (c.DataContext is MessageItem { Media: PictureVm { CanAutoplay: true } pic } && p.Y >= 0 && p.Y + c.Bounds.Height <= sv.Viewport.Height
                && Math.Abs(p.Y + c.Bounds.Height / 2 - mid) is var dist && dist < bestDist) (auto, bestDist) = (pic, dist);
            if (p.Y > mid || p.Y + c.Bounds.Height < mid) continue;
            if (c.DataContext is FeedItem f) vm.VisibleMessageIndex = f.MessageIndex;
        }
        vm.AutoPlay(auto);
    }
}
