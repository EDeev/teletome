using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Teletome.App.Controls;

/* Выделение пальцем, как в обычных приложениях телефона: долгое нажатие выделяет слово, две ручки двигают границы, рядом
   полоска «Копировать · Всё · Ещё». Живёт поверх окна (OverlayLayer), поэтому ручки не спорят с прокруткой ленты.
   Выделение одно на всё приложение: новое, нажатие мимо и кнопка «Назад» снимают прежнее */
public sealed class TouchSelection
{
    const double Knob = 22, Grip = 46;   // видимый кружок и область под палец
    static TouchSelection? current;

    readonly SelText text;
    readonly OverlayLayer layer;
    readonly TopLevel top;
    readonly Border start, end, bar;
    readonly ScrollViewer? scroll;
    readonly DispatcherTimer edge;
    Border? dragged;
    Vector grab;        // от пальца до середины строки у границы: палец держит ручку под строкой, а границу ведёт по строке
    Point finger;       // последнее место пальца, в координатах окна

    public static bool IsOpen => current is not null;

    /* Текст теряет фокус: обычное выделение базовый класс при этом снимает, а сделанное пальцем должно остаться - его и снимут
       пальцем. true - потеря фокуса обработана */
    internal static bool KeepOnLostFocus(SelText text, Action lose)
    {
        if (current is not { } c || c.text != text) return false;
        var (a, b) = (text.SelectionStart, text.SelectionEnd);
        c.placing = c.frozen = true;
        try { lose(); (text.SelectionStart, text.SelectionEnd) = (a, b); }
        finally { c.placing = c.frozen = false; }
        return true;
    }

    bool frozen;

    /* Снять выделение; true, если было что снимать */
    public static bool Close()
    {
        if (current is null) return false;
        current.Dispose();
        return true;
    }

    public static void Start(SelText text, int position)
    {
        Close();
        if (TopLevel.GetTopLevel(text) is not { } top || OverlayLayer.GetOverlayLayer(text) is not { } layer) return;
        var (from, to) = Word(text.ShownText, position);
        if (from == to) return;
        (text.SelectionStart, text.SelectionEnd) = (from, to);
        current = new TouchSelection(text, top, layer);
    }

    TouchSelection(SelText text, TopLevel top, OverlayLayer layer)
    {
        (this.text, this.top, this.layer) = (text, top, layer);
        scroll = text.FindAncestorOfType<ScrollViewer>();
        edge = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => ScrollAtEdge());
        edge.Stop();
        start = Handle();
        end = Handle();
        bar = Bar();
        layer.Children.Add(start);
        layer.Children.Add(end);
        layer.Children.Add(bar);
        text.PropertyChanged += OnText;
        text.DetachedFromVisualTree += OnGone;
        text.LayoutUpdated += OnLayout;
        if (scroll is not null) scroll.ScrollChanged += OnScroll;
        top.AddHandler(InputElement.PointerPressedEvent, OnPressedAnywhere, RoutingStrategies.Tunnel, handledEventsToo: true);
        Place();
    }

    void Dispose()
    {
        current = null;
        edge.Stop();
        text.PropertyChanged -= OnText;
        text.DetachedFromVisualTree -= OnGone;
        text.LayoutUpdated -= OnLayout;
        if (scroll is not null) scroll.ScrollChanged -= OnScroll;
        top.RemoveHandler(InputElement.PointerPressedEvent, OnPressedAnywhere);
        layer.Children.Remove(start);
        layer.Children.Remove(end);
        layer.Children.Remove(bar);
        text.ClearSelection();
    }

    void OnGone(object? s, VisualTreeAttachmentEventArgs e) => Dispose();
    void OnLayout(object? s, EventArgs e) => Place();
    void OnScroll(object? s, ScrollChangedEventArgs e) => Place();

    void OnText(object? s, AvaloniaPropertyChangedEventArgs e)
    {
        if (frozen) return;
        // Строку ленты заняло другое сообщение или выделение сняли в другом месте
        if (e.Property == SelectableTextBlock.SelectionStartProperty || e.Property == SelectableTextBlock.SelectionEndProperty)
        {
            if (dragged is null && text.SelectionStart == text.SelectionEnd) { if (current == this) Dispose(); }
            else Place();
        }
    }

    /* Нажатие мимо снимает выделение; само нажатие при этом работает как обычно */
    void OnPressedAnywhere(object? s, PointerPressedEventArgs e)
    {
        if (e.Source is Visual v && (v == start || v == end || v == bar || start.IsVisualAncestorOf(v) || end.IsVisualAncestorOf(v) || bar.IsVisualAncestorOf(v))) return;
        Dispose();
    }

    // ---- ручки ----

    Border Handle()
    {
        var h = new Border
        {
            Width = Grip, Height = Grip, Background = Brushes.Transparent,
            Child = new Border { Width = Knob, Height = Knob, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) },
        };
        ((Border)h.Child)[!Border.BackgroundProperty] = text.GetResourceObservable("Accent").ToBinding();
        h.PointerPressed += (_, e) =>
        {
            dragged = h;
            finger = e.GetPosition(top);
            grab = Anchor(Index(h)) is { } a ? a - finger : default;
            e.Pointer.Capture(h);
            e.PreventGestureRecognition();
            e.Handled = true;
            bar.IsVisible = false;
        };
        h.PointerMoved += (_, e) =>
        {
            if (dragged != h) return;
            finger = e.GetPosition(top);
            Drag();
            e.Handled = true;
        };
        h.PointerReleased += (_, e) => { Drop(); e.Handled = true; };
        h.PointerCaptureLost += (_, _) => Drop();
        return h;
    }

    int Index(Border h) => h == start ? text.SelectionStart : text.SelectionEnd;

    void Drag()
    {
        if (dragged is null || top.TranslatePoint(finger + grab, text) is not { } p) return;
        var at = Math.Clamp(text.TextLayout.HitTestPoint(p - new Point(text.Padding.Left, text.Padding.Top)).TextPosition, 0, text.ShownText.Length);
        // Границы не сходятся в точку: хотя бы один знак остаётся выделен
        if (dragged == start) { if (at != text.SelectionEnd) text.SelectionStart = at; }
        else if (at != text.SelectionStart) text.SelectionEnd = at;
        edge.IsEnabled = EdgeSpeed() != 0;
    }

    void Drop()
    {
        if (dragged is null) return;
        dragged = null;
        edge.Stop();
        Place();
    }

    /* Палец у верхнего или нижнего края ленты - она едет сама: длинный пост на экран не помещается */
    double EdgeSpeed()
    {
        if (scroll is null || top.TranslatePoint(finger, scroll) is not { } p) return 0;
        const double zone = 56;
        return p.Y < zone ? -Math.Min(14, (zone - p.Y) / 4) : p.Y > scroll.Bounds.Height - zone ? Math.Min(14, (p.Y - scroll.Bounds.Height + zone) / 4) : 0;
    }

    void ScrollAtEdge()
    {
        if (dragged is null || scroll is null) { edge.Stop(); return; }
        var y = Math.Clamp(scroll.Offset.Y + EdgeSpeed(), 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height));
        if (y == scroll.Offset.Y) return;
        scroll.Offset = scroll.Offset.WithY(y);
        Drag();
    }

    /* Середина строки у знака с этим номером, в координатах окна */
    Point? Anchor(int index)
    {
        var r = text.TextLayout.HitTestTextPosition(index);
        return text.TranslatePoint(new Point(r.X + text.Padding.Left, r.Center.Y + text.Padding.Top), top);
    }

    // ---- полоска ----

    Border Bar()
    {
        var items = new StackPanel { Orientation = Orientation.Horizontal };
        void Add(string title, Action run)
        {
            var b = new Button { Content = title, Classes = { "selbar" }, Focusable = false };
            b.Click += (_, _) => run();
            items.Children.Add(b);
        }
        Add("Копировать", () => { ClipText.Copy(text, text.SelectionToCopy); Dispose(); });
        Add("Всё", () =>
        {
            // Границы меняются по одной; если ручки скрещены, между присваиваниями они сходятся - это ещё не «выделение сняли»
            frozen = true;
            try { (text.SelectionStart, text.SelectionEnd) = (0, text.ShownText.Length); }
            finally { frozen = false; }
            Place();
        });
        // Меню открывается после того, как нажатие закончилось: иначе то же нажатие его и закрыло бы
        if (text.MoreMenu is not null) Add("Ещё", () => { var more = text.MoreMenu; Dispose(); if (more is not null) Dispatcher.UIThread.Post(more); });
        return new Border { Child = items, Classes = { "selbar" } };
    }

    bool placing;

    void Place()
    {
        if (placing || current is not null && current != this) return;
        if (!text.IsEffectivelyVisible) { if (current == this) Dispose(); return; }   // ленту закрыл другой раздел
        placing = true;
        try
        {
            Put(start, text.SelectionStart);
            Put(end, text.SelectionEnd);
            var (a, b) = (Math.Min(text.SelectionStart, text.SelectionEnd), Math.Max(text.SelectionStart, text.SelectionEnd));
            if (dragged is not null || Corner(a) is not { } from || Corner(b) is not { } to) { bar.IsVisible = false; return; }
            bar.Measure(Size.Infinity);
            var size = bar.DesiredSize;
            var view = View();
            var y = from.Top - size.Height - 10;                        // над выделением
            if (y < view.Top + 4) y = to.Bottom + Knob + 14;            // не помещается - под ним
            if (y + size.Height > view.Bottom - 4) y = view.Center.Y;   // выделение больше экрана - посередине
            Canvas.SetLeft(bar, Math.Clamp((from.X + to.X) / 2 - size.Width / 2, 8, Math.Max(8, layer.Bounds.Width - size.Width - 8)));
            Canvas.SetTop(bar, y);
            bar.IsVisible = from.Top < view.Bottom && to.Bottom > view.Top;
        }
        finally { placing = false; }
    }

    /* Видимая часть ленты в координатах слоя; оба угла переводятся отдельно, потому что лента бывает увеличена, а слой нет */
    Rect View() => scroll is not null && scroll.TranslatePoint(default, layer) is { } a && scroll.TranslatePoint(new Point(scroll.Bounds.Width, scroll.Bounds.Height), layer) is { } b
        ? new Rect(a, b) : new Rect(layer.Bounds.Size);

    /* Прямоугольник знака в координатах слоя */
    Rect? Corner(int index)
    {
        var r = text.TextLayout.HitTestTextPosition(index);
        var pad = new Point(text.Padding.Left, text.Padding.Top);
        return text.TranslatePoint(r.TopLeft + pad, layer) is { } a && text.TranslatePoint(r.BottomLeft + pad, layer) is { } b ? new Rect(a, b) : null;
    }

    void Put(Border h, int index)
    {
        if (Corner(index) is not { } r) { h.IsVisible = false; return; }
        // Левая ручка хвостиком вправо, правая влево - как в Android; стороны зависят от того, какая граница сейчас левее
        var left = index == Math.Min(text.SelectionStart, text.SelectionEnd);
        ((Border)h.Child!).CornerRadius = left ? new CornerRadius(Knob / 2, 0, Knob / 2, Knob / 2) : new CornerRadius(0, Knob / 2, Knob / 2, Knob / 2);
        Canvas.SetLeft(h, r.X - Grip / 2 + (left ? -Knob / 2 : Knob / 2));
        Canvas.SetTop(h, r.Bottom - 2);
        var view = View();
        h.IsVisible = h == dragged || r.Bottom > view.Top && r.Bottom < view.Bottom;   // граница уехала за край ленты - ручку не показываем
    }

    /* Слово под пальцем; между словами - ближайшее следующее, а за последним - предыдущее */
    internal static (int From, int To) Word(string s, int at)
    {
        static bool In(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' || char.IsSurrogate(c) || c == '‍' || c == '️';
        if (s.Length == 0) return (0, 0);
        var i = Math.Clamp(at, 0, s.Length - 1);
        if (!In(s[i]))
        {
            var next = i;
            while (next < s.Length && !In(s[next])) next++;
            if (next < s.Length) i = next;
            else { while (i >= 0 && !In(s[i])) i--; if (i < 0) return (0, s.Length); }
        }
        var (a, b) = (i, i);
        while (a > 0 && In(s[a - 1])) a--;
        while (b < s.Length && In(s[b])) b++;
        return (a, b);
    }
}
