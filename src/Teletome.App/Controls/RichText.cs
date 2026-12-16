using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Teletome.Core.Model;

namespace Teletome.App.Controls;

/* Текст сообщения с разметкой Telegram: жирный, курсив, код, ссылки, упоминания, спойлеры, цитаты; подсветка найденного.
   Ссылки открываются щелчком (место щелчка → фрагмент текста). Meta — невидимый хвост длиной со строку времени: время
   рисуется поверх в правом нижнем углу пузыря и не наезжает на последнюю строку (как в Telegram). Текст выделяется мышью;
   закрытый скрытый текст и хвост под время в буфер обмена не попадают */
public sealed class RichText : SelText
{
    protected override Type StyleKeyOverride => typeof(RichText);

    /* Меню у текста своё, общее с пузырём (ChatView): «Закладка», «Копировать выделенное»… */
    protected override Avalonia.Controls.Primitives.FlyoutBase? BuildMenu() => null;

    public static readonly StyledProperty<IReadOnlyList<TextSpan>?> SpansProperty =
        AvaloniaProperty.Register<RichText, IReadOnlyList<TextSpan>?>(nameof(Spans));
    public static readonly StyledProperty<IReadOnlyList<(int Start, int Length)>?> HighlightsProperty =
        AvaloniaProperty.Register<RichText, IReadOnlyList<(int Start, int Length)>?>(nameof(Highlights));
    public static readonly StyledProperty<bool> CurrentHitProperty = AvaloniaProperty.Register<RichText, bool>(nameof(CurrentHit));
    public static readonly StyledProperty<string?> MetaProperty = AvaloniaProperty.Register<RichText, string?>(nameof(Meta));
    public static readonly StyledProperty<System.Windows.Input.ICommand?> LinkCommandProperty =
        AvaloniaProperty.Register<RichText, System.Windows.Input.ICommand?>(nameof(LinkCommand));

    /* Настройка «Показывать скрытый текст сразу»: спойлеры открыты у всех сообщений */
    public static bool ShowSpoilers { get => showSpoilers; set { if (showSpoilers == value) return; showSpoilers = value; SpoilersChanged?.Invoke(); } }
    static bool showSpoilers;
    static event Action? SpoilersChanged;

    readonly List<(int Start, int End, TextSpan Span)> map = [];
    readonly HashSet<int> revealed = [];

    static RichText()
    {
        SpansProperty.Changed.AddClassHandler<RichText>((t, _) => { t.revealed.Clear(); t.ClearSelection(); t.Rebuild(); });
        HighlightsProperty.Changed.AddClassHandler<RichText>((t, _) => t.Rebuild());
        CurrentHitProperty.Changed.AddClassHandler<RichText>((t, _) => t.Rebuild());
        MetaProperty.Changed.AddClassHandler<RichText>((t, _) => t.Rebuild());
    }

    public RichText()
    {
        TextWrapping = TextWrapping.Wrap;
        ActualThemeVariantChanged += (_, _) => Rebuild();
        AttachedToVisualTree += (_, _) => { SpoilersChanged += Rebuild; Rebuild(); };
        DetachedFromVisualTree += (_, _) => { SpoilersChanged -= Rebuild; Shimmer(false); };
    }

    // ---- скрытый текст: мерцающие точки, как в Telegram (макет) ----

    /* Плитка точек по цвету темы; общий сдвиг двигает все плитки сразу */
    static readonly Dictionary<Color, DrawingBrush> dots = [];
    static readonly TranslateTransform shift = new();
    static readonly Avalonia.Threading.DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(200) };
    static event Action? Ticked;
    static int step;
    bool shimmering;
    static readonly Cursor Hand = new(StandardCursorType.Hand), Beam = new(StandardCursorType.Ibeam);

    static RichText Init() { tick.Tick += (_, _) => { step++; shift.X = step % 5; shift.Y = step * 2 % 7; Ticked?.Invoke(); }; return null!; }
    static readonly RichText _init = Init();

    static DrawingBrush Dots(Color c)
    {
        if (dots.TryGetValue(c, out var b)) return b;
        var dot = new SolidColorBrush(c);
        var g = new DrawingGroup();
        g.Children.Add(new GeometryDrawing { Brush = new SolidColorBrush(c, 0.14), Geometry = new RectangleGeometry(new Rect(0, 0, 7, 7)) });
        g.Children.Add(new GeometryDrawing { Brush = dot, Geometry = new EllipseGeometry(new Rect(0.6, 0.6, 1.8, 1.8)) });
        g.Children.Add(new GeometryDrawing { Brush = dot, Geometry = new EllipseGeometry(new Rect(4.2, 3.4, 1.4, 1.4)) });
        g.Children.Add(new GeometryDrawing { Brush = new SolidColorBrush(c, 0.6), Geometry = new EllipseGeometry(new Rect(1.8, 4.8, 1.2, 1.2)) });
        return dots[c] = new DrawingBrush(g)
        {
            TileMode = TileMode.Tile, Stretch = Stretch.None,
            DestinationRect = new RelativeRect(0, 0, 7, 7, RelativeUnit.Absolute), Transform = shift,
        };
    }

    void Redraw() => InvalidateVisual();

    /* Таймер идёт, только пока на экране есть закрытый спойлер */
    void Shimmer(bool on)
    {
        if (on == shimmering) return;
        shimmering = on;
        if (on) { Ticked += Redraw; tick.Start(); }
        else { Ticked -= Redraw; if (Ticked is null) tick.Stop(); }
    }

    public IReadOnlyList<TextSpan>? Spans { get => GetValue(SpansProperty); set => SetValue(SpansProperty, value); }
    public IReadOnlyList<(int Start, int Length)>? Highlights { get => GetValue(HighlightsProperty); set => SetValue(HighlightsProperty, value); }
    public bool CurrentHit { get => GetValue(CurrentHitProperty); set => SetValue(CurrentHitProperty, value); }
    public string? Meta { get => GetValue(MetaProperty); set => SetValue(MetaProperty, value); }
    public System.Windows.Input.ICommand? LinkCommand { get => GetValue(LinkCommandProperty); set => SetValue(LinkCommandProperty, value); }

    IBrush Brush(string key, IBrush fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out var v) && v is IBrush b ? b : fallback;

    void Rebuild()
    {
        var inlines = new InlineCollection();
        map.Clear();
        var accent = Brush("Accent", Brushes.DodgerBlue);
        var code = Brush("Code", Brushes.IndianRed);
        var hl = Brush(CurrentHit ? "HighlightCurrent" : "Highlight", Brushes.Gold);
        var muted = Brush("Muted", Brushes.Gray);
        var marks = Highlights ?? [];
        var pos = 0;
        var spans = Spans ?? [];
        length = spans.Sum(s => s.Text.Length);
        for (var si = 0; si < spans.Count; si++)
        {
            var s = spans[si];
            var start = pos;
            var end = pos + s.Text.Length;
            pos = end;
            map.Add((start, end, s));
            // Фрагмент режется по границам подсветки
            var cuts = new SortedSet<int> { start, end };
            foreach (var (ms, ml) in marks)
            {
                if (ms + ml <= start || ms >= end) continue;
                cuts.Add(Math.Max(start, ms));
                cuts.Add(Math.Min(end, ms + ml));
            }
            var points = cuts.ToList();
            for (var k = 0; k + 1 < points.Count; k++)
            {
                var a = points[k];
                var b = points[k + 1];
                var run = new Run(s.Text.Substring(a - start, b - a));
                Style(run, s, si, accent, code, muted);
                if (marks.Any(m => m.Start <= a && m.Start + m.Length >= b)) run.Background = hl;
                inlines.Add(run);
            }
        }
        Shimmer(IsAttachedToVisualTree() && hidden);
        hidden = false;
        if (!string.IsNullOrEmpty(Meta))
            inlines.Add(new Run(" " + Meta + " ") { FontSize = 12, Foreground = Brushes.Transparent });
        Inlines = inlines;
    }

    bool hidden;

    // ---- выделение ----

    /* Длина самого текста, без хвоста под время */
    int length;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // Хвост под время невидим: выделение до конца не должно красить пустое место
        if (change.Property == SelectionStartProperty && SelectionStart > length) SetCurrentValue(SelectionStartProperty, length);
        else if (change.Property == SelectionEndProperty && SelectionEnd > length) SetCurrentValue(SelectionEndProperty, length);
    }

    bool IsHidden(int index) => map[index].Span.Kind == SpanKind.Spoiler && !revealed.Contains(index) && !ShowSpoilers;

    internal override string ShownText => string.Concat((Spans ?? []).Select(s => s.Text));

    /* Меню пузыря, в котором стоит текст: закладка, ответ, ссылка */
    internal override Action? MoreMenu
    {
        get
        {
            if (this.GetVisualAncestors().OfType<Control>().FirstOrDefault(c => c.ContextMenu is not null) is not { } owner) return null;
            var (selected, visible) = (TextToCopy(), VisibleText);   // к открытию меню выделение уже снято
            return () =>
            {
                // Запрос без места, как с клавиатуры: меню встанет у сообщения. Обычный Open ставит его к указателю, а пальца на
                // экране уже нет, и на телефоне меню не появлялось
                owner.RaiseEvent(new ContextRequestedEventArgs());
                if (DataContext is ViewModels.MessageItem m) (m.SelectedText, m.VisibleText) = (selected.Length > 0 ? selected : null, visible);
            };
        }
    }

    protected override string AllText() => Slice(0, length);
    protected override string TextToCopy() => Slice(Math.Min(SelectionStart, SelectionEnd), Math.Max(SelectionStart, SelectionEnd));

    string Slice(int from, int to)
    {
        var text = new System.Text.StringBuilder();
        for (var i = 0; i < map.Count; i++)
        {
            var (start, end, span) = map[i];
            var (a, b) = (Math.Max(from, start), Math.Min(to, end));
            if (a >= b) continue;
            text.Append(IsHidden(i) ? "[скрытый текст]" : span.Text[(a - start)..(b - start)]);
        }
        return text.ToString();
    }

    /* Весь текст так, как его видно: закрытый скрытый текст заменён пометкой. Его берёт «Копировать текст» */
    public string VisibleText => AllText();

    /* Для меню сообщения: что выделено под указателем и на какую ссылку нажали */
    public (string? Selected, string? Link) At(Point position)
    {
        var hit = TextLayout.HitTestPoint(position - new Point(Padding.Left, Padding.Top));
        var (from, to) = (Math.Min(SelectionStart, SelectionEnd), Math.Max(SelectionStart, SelectionEnd));
        var selected = from < to && hit.TextPosition >= from && hit.TextPosition <= to ? TextToCopy() : null;
        return (selected, hit.IsInside && SpanAt(hit.TextPosition) is var i and >= 0 && !IsHidden(i) ? map[i].Span.Target : null);
    }

    int SpanAt(int position) => map.FindIndex(m => position >= m.Start && position < m.End);

    /* Открывается меню сообщения: фокус уходит в него, а выделение остаётся видимым */
    public bool KeepSelection { get; set; }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        var (start, end) = (SelectionStart, SelectionEnd);
        base.OnLostFocus(e);
        if (!KeepSelection) return;
        KeepSelection = false;
        SetCurrentValue(SelectionStartProperty, start);
        SetCurrentValue(SelectionEndProperty, end);
    }

    bool IsAttachedToVisualTree() => TopLevel.GetTopLevel(this) is not null;

    void Style(Run run, TextSpan s, int index, IBrush accent, IBrush code, IBrush muted)
    {
        switch (s.Kind)
        {
            case SpanKind.Bold: run.FontWeight = FontWeight.SemiBold; break;
            case SpanKind.Italic: run.FontStyle = FontStyle.Italic; break;
            case SpanKind.Underline: run.TextDecorations = Avalonia.Media.TextDecorations.Underline; break;
            case SpanKind.Strikethrough: run.TextDecorations = Avalonia.Media.TextDecorations.Strikethrough; break;
            case SpanKind.Code:
            case SpanKind.Pre:
                run.FontFamily = new FontFamily("JetBrains Mono, Cascadia Mono, DejaVu Sans Mono, Consolas, monospace");
                run.FontSize = FontSize * 0.92;
                run.Foreground = code;
                break;
            case SpanKind.Link or SpanKind.TextLink or SpanKind.Email or SpanKind.Phone or SpanKind.Mention or SpanKind.MentionName
                or SpanKind.Hashtag or SpanKind.Cashtag or SpanKind.BotCommand:
                run.Foreground = accent;
                break;
            case SpanKind.Blockquote: run.FontStyle = FontStyle.Italic; run.Foreground = muted; break;
            case SpanKind.Spoiler when !revealed.Contains(index) && !ShowSpoilers:
                run.Foreground = Brushes.Transparent;
                run.Background = muted is ISolidColorBrush sc ? Dots(sc.Color) : muted;
                hidden = true;
                break;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        var p = e.GetPosition(this) - new Point(Padding.Left, Padding.Top);
        if (SelectionStart != SelectionEnd) return;   // выделяли текст, а не нажимали на ссылку
        var hit = TextLayout.HitTestPoint(p);
        if (!hit.IsInside || SpanAt(hit.TextPosition) is not (var i and >= 0)) return;
        var span = map[i].Span;
        if (span.Kind == SpanKind.Spoiler && revealed.Add(i)) { Rebuild(); e.Handled = true; return; }
        if (span.Target is { } url && LinkCommand?.CanExecute(url) == true) { LinkCommand.Execute(url); e.Handled = true; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this) - new Point(Padding.Left, Padding.Top);
        var hit = TextLayout.HitTestPoint(p);
        var link = hit.IsInside && map.Any(m => hit.TextPosition >= m.Start && hit.TextPosition < m.End && (m.Span.Target is not null || m.Span.Kind == SpanKind.Spoiler));
        Cursor = link ? Hand : Beam;
    }
}
