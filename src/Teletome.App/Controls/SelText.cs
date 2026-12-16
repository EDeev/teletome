using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Teletome.App.Controls;

/* Текст, который можно выделить мышью и скопировать (Ctrl+C или правая кнопка). Выглядит как обычный TextBlock: стили
   приложения для TextBlock действуют и на него. Внутрь кнопки не ставить - нажатие забирает себе текст */
public class SelText : SelectableTextBlock
{
    static readonly Cursor Beam = new(StandardCursorType.Ibeam);

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public SelText()
    {
        this[!SelectionBrushProperty] = this.GetResourceObservable("Selection").ToBinding();
        if (!Views.Device.IsTouch) Cursor = Beam;
        ContextFlyout = BuildMenu();
        AddHandler(ContextRequestedEvent, OnHold, RoutingStrategies.Tunnel);
        AddHandler(CopyingToClipboardEvent, (_, e) => { e.Handled = true; ClipText.Copy(this, TextToCopy()); });
    }

    protected virtual Avalonia.Controls.Primitives.FlyoutBase? BuildMenu()
    {
        var copy = new MenuItem { Header = "Копировать" };
        // Ничего не выделено - копируется весь текст: ради одной строки выделять её не нужно
        copy.Click += (_, _) => ClipText.Copy(this, SelectionStart == SelectionEnd ? AllText() : TextToCopy());
        return new MenuFlyout { Items = { copy } };
    }

    /* Текст без невидимого хвоста под время: по нему считаются слова и границы при выделении пальцем */
    internal virtual string ShownText => Inlines is { Count: > 0 } i ? i.Text ?? "" : Text ?? "";
    internal string SelectionToCopy => TextToCopy();

    /* «Ещё» в полоске над выделенным: меню сообщения. null - меню нет, кнопки тоже */
    internal virtual Action? MoreMenu => null;

    protected virtual string AllText() => Inlines is { Count: > 0 } i ? i.Text ?? "" : Text ?? "";
    protected virtual string TextToCopy() => SelectedText;

    /* Обычное нажатие пальцем не трогаем: оно прокручивает ленту и открывает ссылки. Выделяет долгое (OnHold) */
    bool touched;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        touched = e.Pointer.Type == PointerType.Touch;
        if (!touched) base.OnPointerPressed(e);
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        if (!TouchSelection.KeepOnLostFocus(this, () => base.OnLostFocus(e))) base.OnLostFocus(e);
    }

    /* Палец после долгого нажатия дрожит: без этого базовый класс вёл бы за ним границу, как за мышью */
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch) base.OnPointerMoved(e);
    }

    /* Долгое нажатие пальцем приходит как запрос меню: вместо меню выделяется слово (TouchSelection) */
    void OnHold(object? sender, ContextRequestedEventArgs e)
    {
        if (!touched || !e.TryGetPosition(this, out var p)) return;
        var hit = TextLayout.HitTestPoint(p - new Point(Padding.Left, Padding.Top));
        if (hit.TextPosition >= ShownText.Length && !hit.IsInside) return;   // мимо текста, у времени сообщения, - обычное меню
        e.Handled = true;
        TouchSelection.Start(this, hit.TextPosition);
    }
}

/* Буфер обмена: занят другой программой или недоступен - не повод ронять приложение */
public static class ClipText
{
    public static async void Copy(Visual from, string? text)
    {
        if (string.IsNullOrEmpty(text) || TopLevel.GetTopLevel(from)?.Clipboard is not { } cb) return;
        try { await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(cb, text); }
        catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or InvalidOperationException or TimeoutException or IOException)
        {
            System.Diagnostics.Trace.WriteLine("Буфер обмена: " + e.Message);
        }
    }
}
