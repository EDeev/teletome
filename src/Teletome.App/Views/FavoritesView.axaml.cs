using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Teletome.App.ViewModels;

namespace Teletome.App.Views;

public partial class FavoritesView : UserControl
{
    public FavoritesView()
    {
        InitializeComponent();
        // На Android экран пересоздаётся, а данные остаются: подписка живёт, только пока экран в окне
        AttachedToVisualTree += (_, _) => Watch(DataContext as FavoritesViewModel);
        DetachedFromVisualTree += (_, _) => Watch(null);
        DataContextChanged += (_, _) => { if (this.IsAttachedToVisualTree()) Watch(DataContext as FavoritesViewModel); };
        Scroll.ScrollChanged += (_, e) =>
        {
            // Высота списка или окна изменилась (новая карточка, поворот телефона, крупнее шрифт) - стояли внизу, внизу и остаёмся.
            // Не изменилась - значит, список подвинул человек, и от него зависит, держаться ли низа дальше
            if (Math.Abs(e.ExtentDelta.Y) + Math.Abs(e.ViewportDelta.Y) > 0.5) { if (atEnd) Scroll.ScrollToEnd(); }
            else atEnd = Scroll.Offset.Y >= Scroll.Extent.Height - Scroll.Viewport.Height - 2;
            if (!loading && Scroll.Offset.Y < 600 && watched?.HasMore == true) { loading = true; Dispatcher.UIThread.Post(More, DispatcherPriority.Loaded); }
        };
    }

    FavoritesViewModel? watched;
    bool loading;       // порция сверху уже заказана
    bool atEnd;

    void Watch(FavoritesViewModel? vm)
    {
        if (watched == vm) return;
        if (watched is not null) { watched.ShowEnd -= ToEnd; if (watched.Around == Keep) watched.Around = null; }
        watched = vm;
        if (vm is null) return;
        vm.ShowEnd += ToEnd;
        vm.Around = Keep;
        ToEnd();
    }

    /* Долистали почти до верха - добавить карточек сверху */
    void More()
    {
        loading = false;
        if (watched?.HasMore == true && Scroll.Viewport.Height > 0 && Scroll.Offset.Y < 600) watched.More();
    }

    /* Изменить список карточек так, чтобы видимое осталось на месте, даже если выше что-то добавили или убрали */
    void Keep(Action change)
    {
        if (atEnd || !IsEffectivelyVisible || Scroll.Viewport.Height <= 0) { change(); return; }
        double? Top(FavoriteCard c) => Items.ContainerFromItem(c) is { } row && row.TranslatePoint(default, Scroll) is { } p ? p.Y : null;
        var seen = watched!.Shown.Select(c => (Card: c, Y: Top(c), Height: Items.ContainerFromItem(c)?.Bounds.Height ?? 0))
            .Where(x => x.Y is { } y && y + x.Height > 0 && y < Scroll.Viewport.Height).ToList();
        change();
        Scroll.UpdateLayout();
        foreach (var (card, was, _) in seen)
        {
            if (Top(card) is not { } now) continue;     // её-то и убрали - равняемся по следующей
            Scroll.Offset = Scroll.Offset.WithY(Math.Max(0, Scroll.Offset.Y + now - was!.Value));
            return;
        }
    }

    void ToEnd()
    {
        atEnd = true;
        Dispatcher.UIThread.Post(() => { if (atEnd) Scroll.ScrollToEnd(); }, DispatcherPriority.Loaded);
    }

    /* Телефон: слева «назад» к списку вместо крестика справа */
    public bool IsPhone { set { BackButton.IsVisible = value; CloseButton.IsVisible = !value; } }
}
