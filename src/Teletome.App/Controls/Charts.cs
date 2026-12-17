using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Teletome.App.Controls;

/* Графики статистики — один цвет (акцент): люди различаются аватаром и подписью, а не цветом (так графики читаются и при
   дальтонизме; проверено валидатором палитры при согласовании макета). Подсказка у столбика и клетки — при наведении */
public abstract class ChartBase : Control
{
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<ChartBase, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> LabelProperty = AvaloniaProperty.Register<ChartBase, IBrush?>(nameof(Label));
    public static readonly StyledProperty<IReadOnlyList<string>?> TipsProperty = AvaloniaProperty.Register<ChartBase, IReadOnlyList<string>?>(nameof(Tips));

    static ChartBase() => AffectsRender<ChartBase>(FillProperty, LabelProperty);

    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    /* Подсказки по номеру элемента (столбика, клетки) */
    public IReadOnlyList<string>? Tips { get => GetValue(TipsProperty); set => SetValue(TipsProperty, value); }

    protected abstract int HitTest(Point p);

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var i = HitTest(e.GetPosition(this));
        ToolTip.SetTip(this, Tips is { } t && i >= 0 && i < t.Count ? t[i] : null);
    }
}

/* Вертикальные столбики: значения, у самого большого — подпись числом */
public sealed class Bars : ChartBase
{
    public static readonly StyledProperty<IReadOnlyList<int>?> ValuesProperty = AvaloniaProperty.Register<Bars, IReadOnlyList<int>?>(nameof(Values));
    public static readonly StyledProperty<double> GapProperty = AvaloniaProperty.Register<Bars, double>(nameof(Gap), 6);

    static Bars() => AffectsRender<Bars>(ValuesProperty, GapProperty);

    public IReadOnlyList<int>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public double Gap { get => GetValue(GapProperty); set => SetValue(GapProperty, value); }

    protected override int HitTest(Point p) => Values is { Count: > 0 } v ? Math.Clamp((int)(p.X / Bounds.Width * v.Count), 0, v.Count - 1) : -1;

    public override void Render(DrawingContext ctx)
    {
        if (Values is not { Count: > 0 } v || Fill is null) return;
        var max = Math.Max(1, v.Max());
        var top = 18.0;
        var slot = Bounds.Width / v.Count;
        var gap = Math.Min(Gap, slot * 0.3);
        var peak = v.ToList().IndexOf(v.Max());
        for (var i = 0; i < v.Count; i++)
        {
            var h = v[i] == 0 ? 0 : 3 + (Bounds.Height - top - 3) * v[i] / max;
            var r = new Rect(i * slot + gap / 2, Bounds.Height - h, Math.Max(1, slot - gap), h);
            using (ctx.PushOpacity(i == peak ? 1 : 0.55))
                ctx.DrawRectangle(Fill, null, r, Math.Min(4, r.Width / 2), Math.Min(4, r.Width / 2));
        }
        if (Label is { } lb && v[peak] > 0)
        {
            var t = new FormattedText(v[peak].ToString("N0"), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(Avalonia.Controls.Documents.TextElement.GetFontFamily(this), FontStyle.Normal, FontWeight.SemiBold), 12, lb);
            var x = Math.Clamp(peak * slot + slot / 2 - t.Width / 2, 0, Math.Max(0, Bounds.Width - t.Width));
            var hPeak = 3 + (Bounds.Height - top - 3);
            ctx.DrawText(t, new Point(x, Bounds.Height - hPeak - 16));
        }
    }
}

/* Тепловая карта «день недели × час» (7 × 24) или календарь по дням (столбцы — недели, строки — дни недели) */
public sealed class HeatGrid : ChartBase
{
    public static readonly StyledProperty<IReadOnlyList<int>?> ValuesProperty = AvaloniaProperty.Register<HeatGrid, IReadOnlyList<int>?>(nameof(Values));
    public static readonly StyledProperty<int> RowsProperty = AvaloniaProperty.Register<HeatGrid, int>(nameof(Rows), 7);
    public static readonly StyledProperty<bool> ColumnMajorProperty = AvaloniaProperty.Register<HeatGrid, bool>(nameof(ColumnMajor));
    public static readonly StyledProperty<double> CellProperty = AvaloniaProperty.Register<HeatGrid, double>(nameof(Cell));

    static HeatGrid()
    {
        AffectsRender<HeatGrid>(ValuesProperty, RowsProperty, ColumnMajorProperty);
        AffectsMeasure<HeatGrid>(ValuesProperty, CellProperty);
    }

    /* Значения подряд: по строкам (строка — день недели) или, при ColumnMajor, по столбцам (как календарь GitHub) */
    public IReadOnlyList<int>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public int Rows { get => GetValue(RowsProperty); set => SetValue(RowsProperty, value); }
    public bool ColumnMajor { get => GetValue(ColumnMajorProperty); set => SetValue(ColumnMajorProperty, value); }

    /* Размер клетки; 0 — растянуть по ширине */
    public double Cell { get => GetValue(CellProperty); set => SetValue(CellProperty, value); }

    int Columns => Values is { Count: > 0 } v ? (v.Count + Rows - 1) / Rows : 0;

    (double W, double H) Size(double width)
    {
        var w = Cell > 0 ? Cell : width / Math.Max(1, Columns);
        return (w, Cell > 0 ? Cell : Math.Min(w * 0.9, 22));
    }

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? Columns * (Cell > 0 ? Cell : 14) : available.Width;
        var (w, h) = Size(width);
        return new Size(Cell > 0 ? Columns * w : width, Rows * h);
    }

    int Index(int row, int col) => ColumnMajor ? col * Rows + row : row * Columns + col;

    protected override int HitTest(Point p)
    {
        var (w, h) = Size(Bounds.Width);
        var col = (int)(p.X / w);
        var row = (int)(p.Y / h);
        if (row < 0 || row >= Rows || col < 0 || col >= Columns) return -1;
        var i = Index(row, col);
        return i < (Values?.Count ?? 0) ? i : -1;
    }

    public override void Render(DrawingContext ctx)
    {
        if (Values is not { Count: > 0 } v || Fill is null) return;
        var (w, h) = Size(Bounds.Width);
        var max = Math.Max(1, v.Max());
        for (var row = 0; row < Rows; row++)
            for (var col = 0; col < Columns; col++)
            {
                var i = Index(row, col);
                if (i >= v.Count) continue;
                var k = v[i] == 0 ? 0.06 : 0.14 + 0.86 * v[i] / max;
                using (ctx.PushOpacity(k))
                    ctx.DrawRectangle(Fill, null, new Rect(col * w + 1, row * h + 1, w - 2, h - 2), 3, 3);
            }
    }
}

/* Линия с заливкой и точкой на максимуме — активность человека по неделям */
public sealed class Sparkline : ChartBase
{
    public static readonly StyledProperty<IReadOnlyList<int>?> ValuesProperty = AvaloniaProperty.Register<Sparkline, IReadOnlyList<int>?>(nameof(Values));
    public static readonly StyledProperty<int> ScaleProperty = AvaloniaProperty.Register<Sparkline, int>(nameof(Scale));

    static Sparkline() => AffectsRender<Sparkline>(ValuesProperty, ScaleProperty);

    public IReadOnlyList<int>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }

    /* Общий максимум для всех линий (сравнимость); 0 — свой */
    public int Scale { get => GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }

    protected override int HitTest(Point p) => Values is { Count: > 1 } v ? Math.Clamp((int)Math.Round(p.X / Bounds.Width * (v.Count - 1)), 0, v.Count - 1) : -1;

    public override void Render(DrawingContext ctx)
    {
        if (Values is not { Count: > 1 } v || Fill is null) return;
        var max = Math.Max(1, Scale > 0 ? Scale : v.Max());
        var pts = v.Select((x, i) => new Point(i * Bounds.Width / (v.Count - 1), Bounds.Height - 2 - (Bounds.Height - 4) * x / max)).ToList();
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(pts[0], false);
            foreach (var p in pts.Skip(1)) g.LineTo(p);
        }
        var area = new StreamGeometry();
        using (var g = area.Open())
        {
            g.BeginFigure(new Point(0, Bounds.Height), true);
            foreach (var p in pts) g.LineTo(p);
            g.LineTo(new Point(Bounds.Width, Bounds.Height));
        }
        using (ctx.PushOpacity(0.12)) ctx.DrawGeometry(Fill, null, area);
        ctx.DrawGeometry(null, new Pen(Fill, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), line);
        var peak = pts[v.ToList().IndexOf(v.Max())];
        ctx.DrawEllipse(Fill, null, peak, 3.5, 3.5);
    }
}

/* Горизонтальная полоска 0…1 на светлой дорожке */
public sealed class Meter : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<Meter, double>(nameof(Value));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<Meter, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<Meter, IBrush?>(nameof(Track));

    static Meter() => AffectsRender<Meter>(ValueProperty, FillProperty, TrackProperty);

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    public Meter() => Height = 10;

    public override void Render(DrawingContext ctx)
    {
        var r = Bounds.Height / 2;
        if (Track is { } t) ctx.DrawRectangle(t, null, new Rect(Bounds.Size), r, r);
        var w = Math.Clamp(Value, 0, 1) * Bounds.Width;
        if (Fill is { } f && w > 0) ctx.DrawRectangle(f, null, new Rect(0, 0, Math.Max(w, Bounds.Height), Bounds.Height), r, r);
    }
}

/* Сетка панелей статистики: 12 колонок, ширина панели — FlowGrid.Span; панели строками, высота строки — по самой высокой.
   На узком экране (телефон) каждая панель во всю ширину */
public sealed class FlowGrid : Panel
{
    public static readonly AttachedProperty<int> SpanProperty = AvaloniaProperty.RegisterAttached<FlowGrid, Control, int>("Span", 12);
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<FlowGrid, double>(nameof(Spacing), 14);

    static FlowGrid() => AffectsParentMeasure<FlowGrid>(SpanProperty);

    public static int GetSpan(Control c) => c.GetValue(SpanProperty);
    public static void SetSpan(Control c, int v) => c.SetValue(SpanProperty, v);
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    /* Ширина панели на узком экране (из 12): 12 — во всю ширину, 6 — по две в ряд */
    public static readonly StyledProperty<int> NarrowProperty = AvaloniaProperty.Register<FlowGrid, int>(nameof(Narrow), 12);
    public int Narrow { get => GetValue(NarrowProperty); set => SetValue(NarrowProperty, value); }

    /* Ширина по умолчанию — для детей без своего Span (например, контейнеры ItemsControl) */
    public static readonly StyledProperty<int> DefaultSpanProperty = AvaloniaProperty.Register<FlowGrid, int>(nameof(DefaultSpan), 12);
    public int DefaultSpan { get => GetValue(DefaultSpanProperty); set => SetValue(DefaultSpanProperty, value); }

    /* Ряд короче 12 колонок растянуть на всю ширину */
    public static readonly StyledProperty<bool> StretchRowsProperty = AvaloniaProperty.Register<FlowGrid, bool>(nameof(StretchRows));
    public bool StretchRows { get => GetValue(StretchRowsProperty); set => SetValue(StretchRowsProperty, value); }

    /* Средняя ширина (480–760): по умолчанию как узкая; плиткам сводки — три в ряд, а не две с одинокой пятой */
    public static readonly StyledProperty<int> MediumProperty = AvaloniaProperty.Register<FlowGrid, int>(nameof(Medium), 0);
    public int Medium { get => GetValue(MediumProperty); set => SetValue(MediumProperty, value); }

    int SpanOf(Control c, double width) => width < 480 || (width < 760 && Medium == 0) ? Narrow : width < 760 ? Medium
        : Math.Clamp(c.IsSet(SpanProperty) ? GetSpan(c) : DefaultSpan, 1, 12);

    List<List<Control>> Rows(double width)
    {
        var rows = new List<List<Control>>();
        var row = new List<Control>();
        var used = 0;
        foreach (var c in Children.Where(c => c.IsVisible))
        {
            var s = SpanOf(c, width);
            if (used + s > 12 && row.Count > 0) { rows.Add(row); row = []; used = 0; }
            row.Add(c);
            used += s;
        }
        if (row.Count > 0) rows.Add(row);
        return rows;
    }

    double ColumnWidth(double width, int span) => (width - Spacing * 11) / 12 * span + Spacing * (span - 1);

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? 1000 : available.Width;
        var height = 0.0;
        foreach (var row in Rows(width))
        {
            var h = 0.0;
            foreach (var c in row)
            {
                c.Measure(new Size(ColumnWidth(width, SpanOf(c, width)), double.PositiveInfinity));
                h = Math.Max(h, c.DesiredSize.Height);
            }
            height += h + Spacing;
        }
        return new Size(width, Math.Max(0, height - Spacing));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var y = 0.0;
        foreach (var row in Rows(final.Width))
        {
            var h = row.Max(c => c.DesiredSize.Height);
            var x = 0.0;
            var used = row.Sum(c => SpanOf(c, final.Width));
            var k = StretchRows && used < 12 ? 12.0 / used : 1;
            foreach (var c in row)
            {
                var span = SpanOf(c, final.Width) * k;
                var w = (final.Width - Spacing * 11) / 12 * span + Spacing * (span - 1);
                c.Arrange(new Rect(x, y, w, h));
                x += w + Spacing;
            }
            y += h + Spacing;
        }
        return final;
    }
}

/* Доска статистики (макет, решение 26): панели во всю ширину (FlowGrid.Span = 12) идут рядами, а половинные между ними —
   в две колонки по фактической высоте. Перебираются все разбиения с сохранением порядка внутри колонки; берётся то, где
   колонки кончаются вровень, из почти равных (±6) — где панели ближе к исходному порядку. Остаток отдаётся
   графикам короткой колонки (CanGrow), а слишком неровные колонки выравнивает график во всю ширину (CanWiden). Уже 760 — одна колонка */
public sealed class Board : Panel
{
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<Board, double>(nameof(Spacing), 16);
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    /* Панель с графиком, который растёт вместе с ней; CanWiden - ещё и может встать во всю ширину */
    public static readonly AttachedProperty<bool> CanGrowProperty = AvaloniaProperty.RegisterAttached<Board, Control, bool>("CanGrow");
    public static readonly AttachedProperty<bool> CanWidenProperty = AvaloniaProperty.RegisterAttached<Board, Control, bool>("CanWiden");
    public static bool GetCanGrow(Control c) => c.GetValue(CanGrowProperty);
    public static void SetCanGrow(Control c, bool v) => c.SetValue(CanGrowProperty, v);
    public static bool GetCanWiden(Control c) => c.GetValue(CanWidenProperty);
    public static void SetCanWiden(Control c, bool v) => c.SetValue(CanWidenProperty, v);

    List<(Control C, Rect R)> plan = [];

    static bool Full(Control c) => FlowGrid.GetSpan(c) >= 12;

    protected override Size MeasureOverride(Size available)
    {
        var w = double.IsInfinity(available.Width) ? 1000 : available.Width;
        var g = Spacing;
        var one = w < 760;
        var colW = one ? w : (w - g) / 2;
        plan = [];
        var y = 0.0;
        var half = new List<Control>();

        void Whole(Control c)
        {
            c.Measure(new Size(w, double.PositiveInfinity));
            plan.Add((c, new Rect(0, y, w, c.DesiredSize.Height)));
            y += c.DesiredSize.Height + g;
        }

        (int[] Col, double[] Tops) Split(List<Control> list)
        {
            var h = list.Select(c => c.DesiredSize.Height).ToArray();
            var mask = h.Length > 18 ? Greedy(h, g) : Best(h, g);
            var col = h.Select((_, i) => (mask >> i) & 1).ToArray();
            var tops = new[] { 0, 1 }.Select(k => h.Where((_, i) => col[i] == k).Sum(x => x + g) - g).ToArray();
            return (col, tops);
        }

        void Flush()
        {
            if (half.Count == 0) return;
            // одинокая половинная панель - во всю ширину: вторая колонка рядом с ней была бы пустой
            if (half.Count == 1) { Whole(half[0]); half.Clear(); return; }
            foreach (var c in half) c.Measure(new Size(colW, double.PositiveInfinity));
            var (col, tops) = Split(half);
            // Колонки сильно разной высоты (обычно панелей нечётное число): график можно вынести вниз во всю ширину, если
            // без него выходит ровнее. Иначе короткую колонку пришлось бы растягивать пустотой внутри панелей
            Control? wide = null;
            if (Math.Abs(tops[0] - tops[1]) > 48 && half.Count > 2)
                foreach (var c in half.Where(GetCanWiden))
                {
                    var rest = half.Where(x => x != c).ToList();
                    var (col2, tops2) = Split(rest);
                    if (Math.Abs(tops2[0] - tops2[1]) >= Math.Abs(tops[0] - tops[1])) continue;
                    (wide, col, tops) = (c, col2, tops2);
                }
            if (wide is not null) half.Remove(wide);
            var bottom = Math.Max(tops[0], tops[1]);
            // остаток достаётся графикам короткой колонки: они растут вместе с панелью; нет графиков - всем поровну
            var grow = new[] { 0, 1 }.Select(k => half.Where((c, i) => col[i] == k && GetCanGrow(c)).ToHashSet()).ToArray();
            for (var k = 0; k < 2; k++) if (grow[k].Count == 0) grow[k] = half.Where((_, i) => col[i] == k).ToHashSet();
            var at = new[] { y, y };
            for (var i = 0; i < half.Count; i++)
            {
                var k = col[i];
                var hh = half[i].DesiredSize.Height + (grow[k].Contains(half[i]) ? (bottom - tops[k]) / grow[k].Count : 0);
                plan.Add((half[i], new Rect(k == 0 ? 0 : colW + g, at[k], colW, hh)));
                at[k] += hh + g;
            }
            y += bottom + g;
            if (wide is not null) Whole(wide);
            half.Clear();
        }

        foreach (var c in Children.Where(c => c.IsVisible))
        {
            if (one)
            {
                Whole(c);
                continue;
            }
            if (!Full(c)) { half.Add(c); continue; }
            Flush();
            Whole(c);
        }
        Flush();
        return new Size(w, Math.Max(0, y - g));
    }

    protected override Size ArrangeOverride(Size final)
    {
        foreach (var (c, r) in plan) c.Arrange(r);
        return final;
    }

    /* Разбиение с колонками вровень; первая панель всегда слева */
    static int Best(double[] h, double g)
    {
        var n = h.Length;
        var total = h.Sum() + g * (n - 2);
        var opts = new List<(int Mask, double Diff, double Pen)>();
        for (var mask = 0; mask < 1 << n; mask += 2)
        {
            double hl = 0, hr = 0, pen = 0; int nl = 0, nr = 0;
            for (var i = 0; i < n; i++)
            {
                var right = (mask >> i & 1) == 1;
                var top = right ? hr + (nr > 0 ? g : 0) : hl + (nl > 0 ? g : 0);
                pen += Math.Abs((top + h[i] / 2) / total * 2 - (i + .5) / n);
                if (right) { hr = top + h[i]; nr++; } else { hl = top + h[i]; nl++; }
            }
            if (nr > 0) opts.Add((mask, Math.Abs(hl - hr), pen));
        }
        var min = opts.Min(o => o.Diff);
        return opts.Where(o => o.Diff <= min + 6).MinBy(o => o.Pen).Mask;
    }

    /* Панелей слишком много для перебора: каждую — в колонку, которая сейчас короче */
    static int Greedy(double[] h, double g)
    {
        double a = 0, b = 0; var mask = 0;
        for (var i = 0; i < h.Length; i++)
            if (b < a) { b += h[i] + g; mask |= 1 << i; } else a += h[i] + g;
        return mask;
    }
}

/* Плитки сводки рядами поровну: в ряд — сколько помещается при ширине не меньше MinItemWidth, по рядам поровну
   (5 → 5, а где не помещается — 3 + 2), плитки растянуты на ширину ряда, без одинокой плитки с пустотой рядом */
public sealed class EvenRows : Panel
{
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<EvenRows, double>(nameof(Spacing), 16);
    public static readonly StyledProperty<double> MinItemWidthProperty = AvaloniaProperty.Register<EvenRows, double>(nameof(MinItemWidth), 150);
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }
    public double MinItemWidth { get => GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }

    List<List<Control>> Rows(double w)
    {
        var items = Children.Where(c => c.IsVisible).ToList();
        if (items.Count == 0) return [];
        // на узком месте плиткам нужно больше ширины: длинные подписи иначе обрезаются
        var min = w < 560 ? Math.Max(MinItemWidth, 140) : w < 800 ? Math.Max(MinItemWidth, 190) : MinItemWidth;
        var cols = Math.Max(1, (int)((w + Spacing) / (min + Spacing)));
        var nRows = (items.Count + cols - 1) / cols;
        var rows = new List<List<Control>>();
        for (int r = 0, at = 0; r < nRows; r++)
        {
            var k = items.Count / nRows + (r < items.Count % nRows ? 1 : 0);
            rows.Add(items.GetRange(at, k));
            at += k;
        }
        return rows;
    }

    protected override Size MeasureOverride(Size available)
    {
        var w = double.IsInfinity(available.Width) ? 1000 : available.Width;
        var y = 0.0;
        foreach (var row in Rows(w))
        {
            var cw = (w - Spacing * (row.Count - 1)) / row.Count;
            var h = 0.0;
            foreach (var c in row) { c.Measure(new Size(cw, double.PositiveInfinity)); h = Math.Max(h, c.DesiredSize.Height); }
            y += h + Spacing;
        }
        return new Size(w, Math.Max(0, y - Spacing));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var y = 0.0;
        foreach (var row in Rows(final.Width))
        {
            var cw = (final.Width - Spacing * (row.Count - 1)) / row.Count;
            var h = row.Max(c => c.DesiredSize.Height);
            for (var i = 0; i < row.Count; i++) row[i].Arrange(new Rect(i * (cw + Spacing), y, cw, h));
            y += h + Spacing;
        }
        return final;
    }
}

/* Полоска покрытия: отрезки 0…1 на общей шкале (сроки экспортов при склейке); Holes — пропуски пунктиром */
public sealed class Coverage : Control
{
    public static readonly StyledProperty<IReadOnlyList<(double From, double To)>?> SegmentsProperty =
        AvaloniaProperty.Register<Coverage, IReadOnlyList<(double From, double To)>?>(nameof(Segments));
    public static readonly StyledProperty<IReadOnlyList<(double From, double To)>?> HolesProperty =
        AvaloniaProperty.Register<Coverage, IReadOnlyList<(double From, double To)>?>(nameof(Holes));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<Coverage, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<Coverage, IBrush?>(nameof(Track));
    public static readonly StyledProperty<IBrush?> HoleProperty = AvaloniaProperty.Register<Coverage, IBrush?>(nameof(Hole));

    static Coverage() => AffectsRender<Coverage>(SegmentsProperty, HolesProperty, FillProperty, TrackProperty);

    public IReadOnlyList<(double From, double To)>? Segments { get => GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }
    public IReadOnlyList<(double From, double To)>? Holes { get => GetValue(HolesProperty); set => SetValue(HolesProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public IBrush? Hole { get => GetValue(HoleProperty); set => SetValue(HoleProperty, value); }

    public Coverage() => Height = 12;

    public override void Render(DrawingContext ctx)
    {
        var r = Bounds.Height / 2;
        if (Track is { } t) ctx.DrawRectangle(t, null, new Rect(Bounds.Size), r, r);
        foreach (var (a, b) in Segments ?? [])
            if (Fill is { } f) ctx.DrawRectangle(f, null, new Rect(a * Bounds.Width, 0, Math.Max(Bounds.Height, (b - a) * Bounds.Width), Bounds.Height), r, r);
        foreach (var (a, b) in Holes ?? [])
            if (Hole is { } h)
                ctx.DrawRectangle(null, new Pen(h, 1.5, new DashStyle([2, 2], 0)), new Rect(a * Bounds.Width, -1, Math.Max(4, (b - a) * Bounds.Width), Bounds.Height + 2), 3, 3);
    }
}

/* Полоса времени плеера: щелчок или протяжка — перемотка (Command с долей 0…1) */
public sealed class SeekBar : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<SeekBar, double>(nameof(Value));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<SeekBar, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<SeekBar, IBrush?>(nameof(Track));
    public static readonly StyledProperty<System.Windows.Input.ICommand?> CommandProperty = AvaloniaProperty.Register<SeekBar, System.Windows.Input.ICommand?>(nameof(Command));
    bool dragging;

    static SeekBar() => AffectsRender<SeekBar>(ValueProperty, FillProperty, TrackProperty);

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public System.Windows.Input.ICommand? Command { get => GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public SeekBar()
    {
        Height = 20;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    public override void Render(DrawingContext ctx)
    {
        var y = Bounds.Height / 2 - 2;
        if (Track is { } t) ctx.DrawRectangle(t, null, new Rect(0, y, Bounds.Width, 4), 2, 2);
        var w = Math.Clamp(Value, 0, 1) * Bounds.Width;
        if (Fill is { } f)
        {
            ctx.DrawRectangle(f, null, new Rect(0, y, w, 4), 2, 2);
            ctx.DrawEllipse(f, null, new Point(w, Bounds.Height / 2), 6, 6);
        }
    }

    void Seek(PointerEventArgs e)
    {
        var v = Math.Clamp(e.GetPosition(this).X / Math.Max(1, Bounds.Width), 0, 1);
        Value = v;
        if (Command?.CanExecute(v) == true) Command.Execute(v);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); dragging = true; e.Pointer.Capture(this); Seek(e); }
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (dragging) Seek(e); }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); dragging = false; e.Pointer.Capture(null); }
}
