using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Teletome.App.ViewModels;

namespace Teletome.App.Views;

public partial class ChatView : UserControl
{
    ChatViewModel? vm;
    bool scrolling;

    public ChatView()
    {
        InitializeComponent();
        Feed.TemplateApplied += (_, _) =>
        {
            if (Feed.Scroll is ScrollViewer sv) sv.ScrollChanged += (_, _) => TrackVisible();
        };
        SearchBox.KeyDown += (_, e) =>
        {
            if (vm is null || e.Key != Key.Enter) return;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) vm.Search.PreviousCommand.Execute(null); else vm.Search.NextCommand.Execute(null);
            e.Handled = true;
        };
    }

    /* «Копировать текст» из меню сообщения */
    async void CopyText(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is MessageItem m && TopLevel.GetTopLevel(this)?.Clipboard is { } cb)
            await cb.SetTextAsync(m.Message.Text.Plain);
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
        if (vm is not null) vm.PropertyChanged -= OnVm;
        vm = DataContext as ChatViewModel;
        if (vm is null) return;
        vm.PropertyChanged += OnVm;
        vm.Search.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName == nameof(SearchViewModel.IsOpen) && vm.Search.IsOpen) Dispatcher.UIThread.Post(() => SearchBox.Focus());
        };
        if (vm.ScrollTarget >= 0) ScrollTo(vm.ScrollTarget);
    }

    void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChatViewModel.ScrollTarget) && vm!.ScrollTarget >= 0) ScrollTo(vm.ScrollTarget);
    }

    /* Прокрутить к строке и поставить её ближе к середине экрана; виртуализация сначала создаёт строку (ScrollIntoView),
       потом выравниваем по её настоящему положению */
    void ScrollTo(int row, int attempt = 0)
    {
        if (row < 0) return;
        // Лента только что получила новый чат — строки появятся после раскладки
        if (row >= Feed.ItemCount || Feed.Scroll is null)
        {
            if (attempt < 20) Dispatcher.UIThread.Post(() => ScrollTo(row, attempt + 1), DispatcherPriority.Background);
            return;
        }
        scrolling = true;
        Feed.ScrollIntoView(row);
        Dispatcher.UIThread.Post(() =>
        {
            if (Feed.ContainerFromIndex(row) is Control c && Feed.Scroll is ScrollViewer sv && c.TranslatePoint(new Point(0, 0), sv) is { } p)
            {
                var y = sv.Offset.Y + p.Y - sv.Viewport.Height / 2 + c.Bounds.Height / 2;
                if (row == Feed.ItemCount - 1) y = sv.Extent.Height;   // последнее — к самому низу, как открывается Telegram
                sv.Offset = new Vector(0, Math.Clamp(y, 0, Math.Max(0, sv.Extent.Height - sv.Viewport.Height)));
            }
            scrolling = false;
            TrackVisible();
        }, DispatcherPriority.Loaded);
    }

    /* Какое сообщение сейчас посередине — для шкалы, месяца и места в сессии */
    void TrackVisible()
    {
        if (vm is null || Feed.Scroll is not ScrollViewer sv) return;
        DownButton.IsVisible = sv.Offset.Y < sv.Extent.Height - sv.Viewport.Height - 200;
        if (scrolling) return;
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
