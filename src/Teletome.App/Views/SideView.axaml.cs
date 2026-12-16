using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Teletome.App.ViewModels;
using Teletome.Core;

namespace Teletome.App.Views;

/* Имя папки и стрелка за ним: имени достаётся всё место, кроме стрелки, но не больше нужного */
public sealed class NameRow : Panel
{
    protected override Size MeasureOverride(Size available)
    {
        Children[1].Measure(available);
        var mark = Children[1].DesiredSize;
        Children[0].Measure(available.WithWidth(Math.Max(0, available.Width - mark.Width)));
        var name = Children[0].DesiredSize;
        return new Size(name.Width + mark.Width, Math.Max(name.Height, mark.Height));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var mark = Children[1].DesiredSize.Width;
        var name = Math.Min(Children[0].DesiredSize.Width, Math.Max(0, final.Width - mark));
        Children[0].Arrange(new Rect(0, 0, name, final.Height));
        Children[1].Arrange(new Rect(name, 0, mark, final.Height));
        return final;
    }
}

public partial class SideView : UserControl
{
    public SideView()
    {
        InitializeComponent();
        // Кнопка строки забирает нажатие себе, поэтому слушаем раньше неё
        List.AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        List.AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        List.AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        List.AddHandler(PointerCaptureLostEvent, (_, _) => { if (dragging) EndDrag(); }, RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);
        // Долгое нажатие открыло меню, а палец ещё на экране: забираем касание себе, иначе отпускание откроет и чат или нажмёт
        // пункт меню, оказавшийся под пальцем
        List.AddHandler(ContextRequestedEvent, (_, _) => { finger?.Capture(List); finger = null; }, RoutingStrategies.Bubble, handledEventsToo: true);
        edge.Tick += (_, _) => ScrollAtEdge();
        List.KeyDown += (_, e) => { if (e.Key == Key.F2 && e.Source is Control { DataContext: SideRow { IsFolder: true } r }) { Side?.RenameCommand.Execute(r); e.Handled = true; } };
    }

    MainViewModel? Main => DataContext as MainViewModel;
    SidebarViewModel? Side => Main?.Sidebar;

    /* Стартовый экран телефона: без кнопки «свернуть», а пока чатов нет - с приветствием вместо кнопок внизу */
    public void SetPhone(Control welcome)
    {
        Collapse.IsVisible = false;
        Welcome.Content = welcome;
    }

    public void UpdatePhone() => Foot.IsVisible = !(Welcome.IsVisible = Side?.IsEmpty == true);

    // ---- меню строки ----

    static SideRow? Row(object? s) => (s as Control)?.DataContext as SideRow;
    void OpenRow(object? s, RoutedEventArgs e) => Side?.OpenCommand.Execute(Row(s));
    void Rename(object? s, RoutedEventArgs e) => Side?.RenameCommand.Execute(Row(s));
    void FolderInside(object? s, RoutedEventArgs e) => Side?.NewFolderInsideCommand.Execute(Row(s));
    void MoveRow(object? s, RoutedEventArgs e) => Side?.AskMoveCommand.Execute(Row(s));
    void PinRow(object? s, RoutedEventArgs e) => Side?.PinCommand.Execute(Row(s));
    void LookRow(object? s, RoutedEventArgs e) => Main?.ChangeLookCommand.Execute(Row(s));
    void SaveRow(object? s, RoutedEventArgs e) => Main?.SaveCopyCommand.Execute(Row(s));
    void DropCopyRow(object? s, RoutedEventArgs e) => Main?.DropCopyCommand.Execute(Row(s));
    void CloseRow(object? s, RoutedEventArgs e) => Main?.CloseChatCommand.Execute(Row(s));
    void RemoveRow(object? s, RoutedEventArgs e) => Main?.RemoveChatCommand.Execute(Row(s));
    void RemoveFolder(object? s, RoutedEventArgs e) => Side?.RemoveFolderCommand.Execute(Row(s));

    // ---- новое имя папки прямо в строке ----

    void RenameShown(object? s, VisualTreeAttachmentEventArgs e)
    {
        if (s is not TextBox { DataContext: SideRow { IsRenaming: true } } box) return;
        Dispatcher.UIThread.Post(() => { box.BringIntoView(); box.Focus(); box.SelectAll(); }, DispatcherPriority.Background);
    }

    void RenameKey(object? s, KeyEventArgs e)
    {
        if (Row(s) is not { } row || e.Key is not (Key.Enter or Key.Escape)) return;
        Side?.EndRename(row, e.Key == Key.Enter);
        e.Handled = true;
    }

    void RenameDone(object? s, RoutedEventArgs e) { if (Row(s) is { } row) Side?.EndRename(row, save: true); }

    // ---- перетаскивание мышью; на телефоне вместо него «Переместить в папку» ----

    readonly DispatcherTimer edge = new() { Interval = TimeSpan.FromMilliseconds(16) };
    SideRow? dragged;
    IPointer? finger;   // палец на строке
    Point pressed, at;
    bool dragging;
    (SideRow? Row, DropPlace Place)? target;

    Button? ButtonAt(Point p)
    {
        foreach (var b in List.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("row")))
            if (b.TranslatePoint(default, this) is { } o && p.Y >= o.Y && p.Y < o.Y + b.Bounds.Height) return b;
        return null;
    }

    void OnPressed(object? s, PointerPressedEventArgs e)
    {
        dragged = null;
        finger = e.Pointer.Type == PointerType.Touch ? e.Pointer : null;
        if (e.Pointer.Type == PointerType.Touch || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Side is not { Query.Length: 0 }) return;
        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is { } x && x.Classes.Contains("crx") || (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true) is not null) return;
        pressed = e.GetPosition(this);
        if (ButtonAt(pressed)?.DataContext is SideRow { IsListed: true, IsRenaming: false } row) dragged = row;
    }

    void OnMoved(object? s, PointerEventArgs e)
    {
        if (dragged is null) return;
        at = e.GetPosition(this);
        if (!dragging)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { dragged = null; return; }
            if (Math.Abs(at.X - pressed.X) + Math.Abs(at.Y - pressed.Y) < 8) return;
            dragging = true;
            e.Pointer.Capture(List);    // кнопка теряет нажатие: отпускание уже не откроет чат
            GhostText.Text = dragged.Name;
            Ghost.IsVisible = true;
            OutZone.IsVisible = dragged.InFolder;
            edge.Start();
        }
        Aim();
        e.Handled = true;
    }

    void Aim()
    {
        Canvas.SetLeft(Ghost, at.X + 12);
        Canvas.SetTop(Ghost, (this.TranslatePoint(at, DragLayer)?.Y ?? at.Y) + 8);
        foreach (var b in List.GetVisualDescendants().OfType<Button>()) { b.Classes.Set("into", false); b.Classes.Set("drag", b.DataContext == dragged && b.Classes.Contains("row")); }
        DropLine.IsVisible = false;
        target = null;
        if (OutZone.IsVisible && OutZone.TranslatePoint(default, this) is { } z && new Rect(z, OutZone.Bounds.Size).Contains(at)) { target = (null, DropPlace.Into); OutZone.BorderThickness = new Thickness(3); return; }
        OutZone.BorderThickness = new Thickness(1.5);
        var button = ButtonAt(at);
        if (button?.DataContext is not SideRow { IsListed: true } row || button.TranslatePoint(default, this) is not { } o)
        {
            // ниже последней строки - в конец списка
            if (button is null && List.TranslatePoint(new Point(0, List.Bounds.Height), this) is { } end && at.Y > end.Y) target = (null, DropPlace.Into);
            return;
        }
        if (!Side!.CanDrop(dragged!.Id, row.Id)) return;
        var k = (at.Y - o.Y) / button.Bounds.Height;
        var place = row.IsFolder ? (k < 0.25 ? DropPlace.Before : k > 0.75 && !row.IsExpanded ? DropPlace.After : DropPlace.Into) : k < 0.5 ? DropPlace.Before : DropPlace.After;
        target = (row, place);
        if (place == DropPlace.Into) { button.Classes.Set("into", true); return; }
        var y = this.TranslatePoint(new Point(o.X, place == DropPlace.Before ? o.Y : o.Y + button.Bounds.Height), DragLayer);
        Canvas.SetLeft(DropLine, y?.X + 8 ?? 0);
        Canvas.SetTop(DropLine, (y?.Y ?? 0) - 1.5);
        DropLine.Width = Math.Max(0, button.Bounds.Width - 16);
        DropLine.IsVisible = true;
    }

    /* У края список едет сам: папка может быть за пределами экрана */
    void ScrollAtEdge()
    {
        if (!dragging || Scroll.TranslatePoint(default, this) is not { } o) return;
        var (top, bottom) = (at.Y - o.Y, o.Y + Scroll.Bounds.Height - at.Y);
        var speed = top < 40 ? -Math.Min(12, (40 - top) / 3) : bottom < 40 ? Math.Min(12, (40 - bottom) / 3) : 0;
        if (speed == 0) return;
        Scroll.Offset = Scroll.Offset.WithY(Math.Clamp(Scroll.Offset.Y + speed, 0, Math.Max(0, Scroll.Extent.Height - Scroll.Viewport.Height)));
        Aim();
    }

    void OnReleased(object? s, PointerReleasedEventArgs e)
    {
        finger = null;
        if (!dragging) { dragged = null; return; }
        var (row, to) = (dragged!, target);
        EndDrag();
        e.Pointer.Capture(null);
        e.Handled = true;
        if (to is { } t) Side?.Drop(row.Id, t.Row?.Id, t.Place);
    }

    void EndDrag()
    {
        dragging = false;
        dragged = null;
        target = null;
        edge.Stop();
        Ghost.IsVisible = DropLine.IsVisible = OutZone.IsVisible = false;
        foreach (var b in List.GetVisualDescendants().OfType<Button>()) { b.Classes.Set("into", false); b.Classes.Set("drag", false); }
    }

    /* Esc во время перетаскивания отменяет его */
    public bool CancelDrag() { if (!dragging) return false; EndDrag(); return true; }
}
