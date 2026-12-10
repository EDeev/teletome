using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Teletome.App.Controls;
using Teletome.App.ViewModels;
using Teletome.Core;

namespace Teletome.App.Views;

/* Статистика картинкой 16:9 по одобренному макету (docs/design/poster, 10.12.2026): холст 1920 × 1080, файл 2560 × 1440.
   Сверху название чата, период и знак, ниже плитки сводки и шесть блоков сеткой из 12 колонок в два ряда. Каждый блок
   свёрстан под свою ячейку и заполняет её целиком: столбцы и тепловая карта тянутся по высоте, участников и сообщений
   столько строк, сколько помещается, календарь на всю ширину (долгий чат - последние два года по неделям, до полугода -
   месяцами с номерами дней), облако слов подбирает размер шрифта под место. Снимки экрана больше не используются:
   растянутые в ячейку, они оставляли пустоты и сдвигали содержимое. Цвета - текущей темы */
public static class StatsPoster
{
    const double W = 1920, H = 1080, Gap = 22;
    const double OutScale = 2560 / W;
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    sealed record Palette(IBrush Page, IBrush Card, IBrush Text, IBrush Muted, IBrush Accent, IBrush Track, IBrush Chip, Color AccentColor, Func<int, IBrush> Ava);

    public static void Save(StatsView view, Panel board, StatsViewModel vm, Stream stream)
    {
        if (vm.Stats is not { } s) return;
        IBrush B(string key, string fallback) =>
            view.TryFindResource(key, view.ActualThemeVariant, out var v) && v is IBrush b ? b : new SolidColorBrush(Color.Parse(fallback));
        var accent = B("Accent", "#2871BA");
        var accentColor = accent is ISolidColorBrush sc ? sc.Color : Color.Parse("#2871BA");
        var p = new Palette(B("Bg2", "#F4F4F5"), B("Bg", "#FFFFFF"), B("Text", "#000000"), B("Muted", "#6B7074"), accent,
            new SolidColorBrush(accentColor, 0.14), B("Tile", "#F1F3F5"), accentColor,
            i => view.TryFindResource("Ava" + Math.Abs(i % 7), view.ActualThemeVariant, out var a) && a is IBrush ab ? ab : accent);

        var root = new Grid { Width = W, Height = H, Background = p.Page, RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        var inner = new Grid { Margin = new Thickness(48, 44, 48, 48), RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        root.Children.Add(inner);
        Grid.SetRowSpan(inner, 3);

        // шапка: «Статистика», название чата, период; справа знак и дата сохранения
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, Gap) };
        var titles = new StackPanel();
        titles.Children.Add(T(vm.Title, 18, p.Muted));
        titles.Children.Add(new TextBlock { Text = vm.Subtitle, FontSize = 40, FontWeight = FontWeight.Bold, Foreground = p.Text, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 4) });
        titles.Children.Add(T(vm.HeroTitle + (string.IsNullOrEmpty(vm.HeroSub) ? "" : " · " + vm.HeroSub), 20, p.Muted));
        head.Children.Add(titles);
        var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right };
        brand.Children.Add(new Logo { Width = 46, Height = 46 });
        brand.Children.Add(new TextBlock { Text = "Teletome", FontSize = 24, FontWeight = FontWeight.SemiBold, Foreground = p.Text, VerticalAlignment = VerticalAlignment.Center });
        right.Children.Add(brand);
        right.Children.Add(new TextBlock { Text = "сохранено " + DateTime.Now.ToString("d MMMM yyyy", Ru), FontSize = 15, Foreground = p.Muted, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) });
        Grid.SetColumn(right, 1);
        head.Children.Add(right);
        inner.Children.Add(head);

        // плитки сводки - в один ряд, поровну
        var kpis = new UniformGrid { Rows = 1, Margin = new Thickness(-Gap / 2, 0, -Gap / 2, Gap) };
        foreach (var k in vm.Kpis)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = k.Value, FontSize = 34, FontWeight = FontWeight.Bold, Foreground = p.Text });
            sp.Children.Add(T(k.Title, 16, p.Muted));
            sp.Children.Add(T(k.Note, 16, p.Muted));
            if (k.Delta is { } d) sp.Children.Add(T(d, 15, p.Accent));
            kpis.Children.Add(new Border { Background = p.Card, CornerRadius = new CornerRadius(18), Padding = new Thickness(22, 18), Margin = new Thickness(Gap / 2, 0), Child = sp });
        }
        Grid.SetRow(kpis, 1);
        inner.Children.Add(kpis);

        // блоки: 12 колонок, два ряда
        var grid = new Grid { Margin = new Thickness(-Gap / 2) };
        for (var i = 0; i < 12; i++) grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        grid.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        grid.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        Grid.SetRow(grid, 2);
        inner.Children.Add(grid);
        var fits = new List<Action>();   // после первой раскладки: сколько строк влезло, какой шрифт у облака слов
        void Add(int row, int col, int span, string title, string sub, Control body, out TextBlock subtitle)
        {
            var dock = new DockPanel();
            var h = new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = p.Text };
            subtitle = new TextBlock { Text = sub, FontSize = 15, Foreground = p.Muted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 16) };
            DockPanel.SetDock(h, Dock.Top); DockPanel.SetDock(subtitle, Dock.Top);
            dock.Children.Add(h); dock.Children.Add(subtitle); dock.Children.Add(body);
            var cardBorder = new Border { Background = p.Card, CornerRadius = new CornerRadius(18), Padding = new Thickness(24, 20, 24, 22), Margin = new Thickness(Gap / 2), ClipToBounds = true, Child = dock };
            Grid.SetRow(cardBorder, row); Grid.SetColumn(cardBorder, col); Grid.SetColumnSpan(cardBorder, span);
            grid.Children.Add(cardBorder);
        }

        if (vm.IsChannel)
        {
            var months = s.ByMonth.ToList();
            var mPeak = months.Count == 0 ? null : months.MaxBy(m => m.Count);
            Add(0, 0, 5, "Посты по месяцам", mPeak is null ? "" : $"больше всего — {Month(mPeak.Month)}, {N(mPeak.Count)}",
                new BarsChart(p, months.Select(m => m.Count).ToList(), Axis(months.Select(m => m.Month).ToList(), 3)), out _);
            var hPeak = s.ByHour.Count == 24 ? s.ByHour.ToList().IndexOf(s.ByHour.Max()) : 0;
            Add(0, 5, 4, "Во сколько публикуют", s.ByHour.Count == 24 && s.ByHour.Max() > 0 ? $"чаще всего — в {hPeak}:00" : "",
                new BarsChart(p, s.ByHour.ToList(), [(0, "0"), (6 / 23.0, "6"), (12 / 23.0, "12"), (18 / 23.0, "18"), (1, "23")]), out _);
            Add(0, 9, 3, "Рубрики и слова", "без служебных слов", Words(p, s, vm, fits), out _);
            Add(1, 0, 6, "Календарь активности", CalendarSub(s), new CalendarChart(p, s.ByDay), out _);
            Add(1, 6, 6, "Реакции", vm.ReactionsTotal, Reactions(p, s, vm), out _);
        }
        else
        {
            var weeks = s.ByWeek.ToList();
            Add(0, 0, 5, "Сообщения по неделям", vm.WeekPeak, new BarsChart(p, weeks.Select(w => w.Count).ToList(), Axis(weeks.Select(w => w.Week).ToList(), 5)), out _);
            Add(0, 5, 4, "Когда пишут", vm.HeatPeak, new HeatChart(p, s.Heat), out _);
            var rows = Writers(p, s);
            Add(0, 9, 3, "Кто сколько пишет", WritersSub(s, null), rows, out var wsub);
            fits.Add(() => wsub.Text = WritersSub(s, rows.Shown < rows.Children.Count ? rows.Shown : null));
            Add(1, 0, 6, "Календарь активности", CalendarSub(s), new CalendarChart(p, s.ByDay), out _);
            Add(1, 6, 3, "Реакции", vm.ReactionsTotal, Reactions(p, s, vm), out _);
            Add(1, 9, 3, "Частые слова", "без служебных слов", Words(p, s, vm, fits), out _);
        }

        Layout(root);
        foreach (var f in fits) f();
        Layout(root);
        using var bmp = new RenderTargetBitmap(new PixelSize((int)(W * OutScale), (int)(H * OutScale)), new Vector(96 * OutScale, 96 * OutScale));
        bmp.Render(root);
        bmp.Save(stream, new PngBitmapEncoderOptions());
    }

    /* Без окна нет диспетчера раскладки: изменённые после первого прохода элементы (размер шрифта облака, подпись блока)
       сами не перемеряются, поэтому сбрасываем раскладку у всего дерева */
    static void Layout(Control root)
    {
        foreach (var v in root.GetSelfAndVisualDescendants().OfType<Layoutable>()) { v.InvalidateMeasure(); v.InvalidateArrange(); }
        root.Measure(new Size(W, H));
        root.Arrange(new Rect(0, 0, W, H));
    }

    static TextBlock T(string text, double size, IBrush brush) =>
        new() { Text = text, FontSize = size, Foreground = brush, TextTrimming = TextTrimming.CharacterEllipsis };

    static string N(int n) => n.ToString("N0", Ru);
    static string Month(DateOnly d) => d.ToString("MMMM yyyy", Ru);
    static string D(DateOnly d) => d.ToString(d.Year == DateTime.Now.Year ? "d MMMM" : "d MMMM yyyy", Ru);

    /* Подписи оси: count равномерно расставленных дат «мес гг» с долей положения 0…1 */
    static IReadOnlyList<(double At, string Text)> Axis(IReadOnlyList<DateOnly> points, int count)
    {
        if (points.Count == 0) return [];
        var n = Math.Min(count, points.Count);
        return Enumerable.Range(0, n).Select(i => n == 1 ? 0 : (double)i / (n - 1))
            .Select(f => (f, points[(int)Math.Round(f * (points.Count - 1))].ToString("MMM yy", Ru).Replace(".", "")))
            .DistinctBy(x => x.Item2).ToList();   // короткий период: две точки в одном месяце дали бы одинаковые подписи
    }

    static string CalendarSub(ChatStats s) => s.TopDays.FirstOrDefault() is { } t
        ? $"рекорд — {D(t.Day)}, {Plural.Messages(t.Count)}; пустых дней — {N(s.PeriodDays - s.ActiveDays)}"
          + (s.ByDay.Count > 728 ? "; показаны последние два года" : "") : "";

    static string WritersSub(ChatStats s, int? shown)
    {
        var avg = s.Participants.Sum(x => x.AverageLength * x.TextMessages) / Math.Max(1, s.Participants.Sum(x => x.TextMessages));
        return $"в среднем {avg:0} знаков в сообщении" + (shown is { } k ? $"; показаны {k} из {s.Participants.Count}" : "");
    }

    static Border Avatar(Palette p, string initials, int color, double size = 34) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = p.Ava(color), VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = initials, Foreground = Brushes.White, FontSize = size * 0.36, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    static TextBlock Empty(Palette p, string text) =>
        new() { Text = text, FontSize = 17, Foreground = p.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };

    /* Кто сколько пишет: строка в две линии - имя и число сверху, полоска на всю ширину снизу */
    static FitRows Writers(Palette p, ChatStats s)
    {
        var rows = new FitRows { MinGap = 6 };
        var max = Math.Max(1, s.Participants.FirstOrDefault()?.Count ?? 1);
        foreach (var x in s.Participants.Take(12))   // в ячейку влезает 5-6 строк; на все участники большой группы дерево не строим
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
            var ava = Avatar(p, x.Who.Initials, x.Who.ColorIndex, 32);
            Grid.SetRowSpan(ava, 2);
            g.Children.Add(ava);
            var name = new TextBlock { Text = x.Who.Name, FontSize = 16, LineHeight = 20, Foreground = p.Text, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 0, 8, 0) };
            Grid.SetColumn(name, 1); g.Children.Add(name);
            var val = new TextBlock { Text = $"{N(x.Count)} · {x.Share * 100:0} %", FontSize = 15, LineHeight = 20, VerticalAlignment = VerticalAlignment.Center, Foreground = p.Muted };
            Grid.SetColumn(val, 2); g.Children.Add(val);
            var bar = new Meter { Value = (double)x.Count / max, Fill = p.Accent, Track = p.Track, Margin = new Thickness(12, 4, 0, 0) };
            Grid.SetRow(bar, 1); Grid.SetColumn(bar, 1); Grid.SetColumnSpan(bar, 2); g.Children.Add(bar);
            rows.Children.Add(g);
        }
        return rows;
    }

    /* Реакции: эмодзи сверху, ниже столько сообщений с реакциями, сколько помещается */
    static Control Reactions(Palette p, ChatStats s, StatsViewModel vm)
    {
        var dock = new DockPanel();
        var chips = new WrapPanel { MaxHeight = 41, ClipToBounds = true };   // один ряд: что не влезло, скрыто, место остаётся сообщениям
        foreach (var e in s.ReactionsByEmoji.Take(8))
            chips.Children.Add(new Border { Background = p.Chip, CornerRadius = new CornerRadius(16), Padding = new Thickness(12, 5), Margin = new Thickness(0, 0, 8, 8),
                Child = new TextBlock { Text = $"{e.Name} {N(e.Count)}", FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = p.Text } });
        DockPanel.SetDock(chips, Dock.Top);
        dock.Children.Add(chips);
        var rows = new FitRows { MinGap = 10, MaxGap = 22, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var r in s.MostReacted.Take(6))
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            var a = r.Message.Author;
            g.Children.Add(Avatar(p, a?.Initials ?? "•", a?.ColorIndex ?? 5));
            var text = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(T(System.Text.RegularExpressions.Regex.Replace(r.Message.Preview.Trim(), @"\s+", " "), 16, p.Text));
            text.Children.Add(T($"{a?.Name ?? vm.Subtitle} · {r.Message.Date.ToString("d MMM yyyy", Ru)}", 14, p.Muted));
            Grid.SetColumn(text, 1); g.Children.Add(text);
            var c = new TextBlock { Text = N(r.Value), FontSize = 17, FontWeight = FontWeight.Bold, Foreground = p.Text, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(c, 2); g.Children.Add(c);
            rows.Children.Add(g);
        }
        dock.Children.Add(s.MostReacted.Count == 0 ? Empty(p, "за этот период реакций нет") : rows);
        return dock;
    }

    /* Частые слова: облако подбирает размер шрифта так, чтобы занять всё место; хэштеги и упоминания внизу */
    static Control Words(Palette p, ChatStats s, StatsViewModel vm, List<Action> fits)
    {
        var dock = new DockPanel();
        var tags = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var t in s.Hashtags.Take(4).Concat(s.Mentions.Take(2)))
            tags.Children.Add(new Border { Background = p.Chip, CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 4), Margin = new Thickness(0, 0, 8, 8),
                Child = new TextBlock { Text = $"{t.Name} {N(t.Count)}", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = p.Text } });
        DockPanel.SetDock(tags, Dock.Bottom);
        if (tags.Children.Count > 0) dock.Children.Add(tags);
        var words = s.Words.Take(24).ToList();
        var cloud = new WrapPanel { ItemSpacing = 16, LineSpacing = 6 };
        var host = new Border { ClipToBounds = true, Child = cloud };
        for (var i = 0; i < words.Count; i++)
            cloud.Children.Add(new TextBlock { Text = words[i].Name, FontWeight = FontWeight.Bold, Foreground = p.Accent, Tag = Math.Pow(1 - (double)i / words.Count, 1.4) });
        dock.Children.Add(words.Count == 0 && tags.Children.Count == 0 ? Empty(p, "слов для облака не набралось") : host);
        fits.Add(() =>
        {
            var size = host.Bounds.Size;
            if (size.Width <= 0 || size.Height <= 0) return;
            void Apply(double k) { foreach (var tb in cloud.Children.OfType<TextBlock>()) tb.FontSize = 14 + k * (double)tb.Tag!; }
            // помещается, если ни одно слово не шире блока и всё облако не выше него
            bool Fits(double k, bool width = true)
            {
                Apply(k);
                foreach (var tb in cloud.Children.OfType<TextBlock>())
                {
                    tb.InvalidateMeasure();
                    tb.Measure(Size.Infinity);
                    if (width && tb.DesiredSize.Width > size.Width) return false;
                }
                cloud.InvalidateMeasure();
                cloud.Measure(new Size(size.Width, double.PositiveInfinity));
                return cloud.DesiredSize.Height <= size.Height;
            }
            // даже мелким шрифтом не влезает - убираем самые редкие слова, а не обрезаем облако по краю
            while (cloud.Children.Count > 1 && !Fits(0, width: false)) cloud.Children.RemoveAt(cloud.Children.Count - 1);
            double lo = 0, hi = 80;
            for (var i = 0; i < 18; i++)
            {
                var mid = (lo + hi) / 2;
                if (Fits(mid)) lo = mid; else hi = mid;
            }
            Apply(lo);
            // слово шире блока даже мелким шрифтом - с многоточием, а не обрезанным краем
            foreach (var tb in cloud.Children.OfType<TextBlock>()) { tb.MaxWidth = size.Width; tb.TextTrimming = TextTrimming.CharacterEllipsis; }
        });
        return dock;
    }

    /* Панель строк: показывает столько строк сверху, сколько помещается (не теснее MinGap), и распределяет их по высоте */
    sealed class FitRows : Panel
    {
        public FitRows() => ClipToBounds = true;
        public double MinGap { get; set; } = 8;
        public double MaxGap { get; set; } = double.PositiveInfinity;   // строк мало - не разносить их по всей высоте
        public int Shown { get; private set; }

        protected override Size MeasureOverride(Size available)
        {
            var w = double.IsInfinity(available.Width) ? 400 : available.Width;
            foreach (var c in Children) c.Measure(new Size(w, double.PositiveInfinity));
            return new Size(w, double.IsInfinity(available.Height) ? Children.Sum(c => c.DesiredSize.Height + MinGap) : available.Height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            var used = 0.0;
            Shown = 0;
            foreach (var c in Children)
            {
                var need = used + c.DesiredSize.Height + (Shown > 0 ? MinGap : 0);
                if (need > final.Height && Shown > 0) break;
                used = need;
                Shown++;
            }
            var heights = Children.Take(Shown).Sum(c => c.DesiredSize.Height);
            var gap = Shown > 1 ? Math.Min(MaxGap, (final.Height - heights) / (Shown - 1)) : 0;
            var y = 0.0;
            for (var i = 0; i < Children.Count; i++)
            {
                var c = Children[i];
                if (i >= Shown) { c.Arrange(new Rect(0, final.Height + 1000, final.Width, c.DesiredSize.Height)); continue; }   // за краем, панель обрезает
                c.Arrange(new Rect(0, y, final.Width, c.DesiredSize.Height));
                y += c.DesiredSize.Height + gap;
            }
            return final;
        }
    }

    static FormattedText Label(string text, double size, IBrush brush, FontWeight weight = FontWeight.Normal) =>
        new(text, Ru, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, weight), size, brush);

    /* Столбцы на всю высоту блока; самый высокий подписан, внизу подписи оси */
    sealed class BarsChart(Palette p, IReadOnlyList<int> values, IReadOnlyList<(double At, string Text)> axis) : Control
    {
        public override void Render(DrawingContext ctx)
        {
            var w = Bounds.Width; var h = Bounds.Height;
            const double axisH = 22, top = 22;
            var n = values.Count;
            if (n == 0 || w <= 0) return;
            var max = Math.Max(1, values.Max());
            var peak = values.ToList().IndexOf(values.Max());
            var gap = w / n > 8 ? 3.0 : w / n > 4 ? 1.5 : 0.6;
            var bw = (w - gap * (n - 1)) / n;
            var area = h - axisH - top;
            var faded = new SolidColorBrush(p.AccentColor, 0.7);
            for (var i = 0; i < n; i++)
            {
                if (values[i] <= 0) continue;   // пустой интервал - без столбика, чтобы не путать с малым числом
                var bh = Math.Max(2, values[i] / (double)max * area);
                var x = i * (bw + gap);
                ctx.DrawRectangle(i == peak ? p.Accent : faded, null, new Rect(x, top + area - bh, bw, bh), Math.Min(3, bw / 2), Math.Min(3, bw / 2));
            }
            var pk = Label(values[peak].ToString("N0", Ru), 14, p.Text, FontWeight.Bold);
            var px = Math.Clamp(peak * (bw + gap) + bw / 2 - pk.Width / 2, 0, w - pk.Width);
            ctx.DrawText(pk, new Point(px, top + area - Math.Max(2, area) - pk.Height - 2 + (area - values[peak] / (double)max * area)));
            foreach (var (at, text) in axis)
            {
                var t = Label(text, 13, p.Muted);
                var x = Math.Clamp(at * w - (at <= 0 ? 0 : at >= 1 ? t.Width : t.Width / 2), 0, w - t.Width);
                ctx.DrawText(t, new Point(x, h - axisH + 6));
            }
        }
    }

    /* Когда пишут: 7 дней × 24 часа, клетки на всю ширину и высоту блока */
    sealed class HeatChart(Palette p, IReadOnlyList<IReadOnlyList<int>> heat) : Control
    {
        static readonly string[] Days = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"];

        public override void Render(DrawingContext ctx)
        {
            const double left = 30, axisH = 22, gap = 4;
            var w = Bounds.Width - left; var h = Bounds.Height - axisH;
            if (heat.Count != 7 || w <= 0 || h <= 0) return;
            var max = Math.Max(1, heat.SelectMany(r => r).DefaultIfEmpty(0).Max());
            var cw = (w - gap * 23) / 24; var ch = (h - gap * 6) / 7;
            for (var d = 0; d < 7; d++)
            {
                var lt = Label(Days[d], 13, p.Muted);
                ctx.DrawText(lt, new Point(0, d * (ch + gap) + ch / 2 - lt.Height / 2));
                for (var hr = 0; hr < 24 && hr < heat[d].Count; hr++)
                {
                    var v = heat[d][hr];
                    var brush = new SolidColorBrush(p.AccentColor, v > 0 ? 0.16 + 0.84 * v / max : 0.07);
                    ctx.DrawRectangle(brush, null, new Rect(left + hr * (cw + gap), d * (ch + gap), cw, ch), 4, 4);
                }
            }
            foreach (var hr in new[] { 0, 6, 12, 18, 23 })
            {
                var t = Label(hr.ToString(CultureInfo.InvariantCulture), 13, p.Muted);
                ctx.DrawText(t, new Point(left + hr * (cw + gap) + cw / 2 - t.Width / 2, h + 6));
            }
        }
    }

    /* Календарь активности: долгий чат - последние один-два года по неделям (столбец - неделя, строки - дни), до полугода -
       месяцы рядом с номерами дней; в обоих случаях клетки заполняют блок */
    sealed class CalendarChart(Palette p, IReadOnlyList<DayCount> days) : Control
    {
        static readonly string[] MonthNames = ["январь", "февраль", "март", "апрель", "май", "июнь", "июль", "август", "сентябрь", "октябрь", "ноябрь", "декабрь"];

        public override void Render(DrawingContext ctx)
        {
            if (days.Count == 0 || Bounds.Width <= 0) return;
            // месяцами с номерами дней - до четырёх месяцев: при большем числе клетки узкие и номера не влезают
            if (days.Select(d => (d.Day.Year, d.Day.Month)).Distinct().Count() <= 4) Months(ctx); else Years(ctx);
        }

        static double Strength(int v, int max) => v > 0 ? 0.2 + 0.8 * Math.Min(1, v / (max * 0.5)) : 0.07;
        IBrush Cell(int v, int max) => new SolidColorBrush(p.AccentColor, Strength(v, max));

        void Years(DrawingContext ctx)
        {
            var w = Bounds.Width; var h = Bounds.Height;
            var blocks = days.Count > 364 ? 2 : 1;   // блок - 364 дня; больше года - два блока, иначе начало периода пропало бы
            const double labelH = 20, legendH = 22, gap = 3, blockGap = 10;
            var blockH = (h - legendH - blockGap * (blocks - 1)) / blocks;
            var map = days.ToDictionary(d => d.Day, d => d.Count);
            var max = Math.Max(1, days.Max(d => d.Count));
            var end = days[^1].Day;
            for (var b = 0; b < blocks; b++)
            {
                var to = end.AddDays(-364 * (blocks - 1 - b));
                var from = to.AddDays(-363);
                if (from < days[0].Day) from = days[0].Day;
                var first = from.AddDays(-(((int)from.DayOfWeek + 6) % 7));
                // у двух блоков одна сетка на 53 недели, иначе короткий первый блок растянулся бы на всю ширину
                var cols = blocks == 2 ? 53 : (to.DayNumber - first.DayNumber) / 7 + 1;
                var y0 = b * (blockH + blockGap);
                ctx.DrawText(Label($"{from.ToString("MMM yyyy", Ru).Replace(".", "")} — {to.ToString("MMM yyyy", Ru).Replace(".", "")}", 13, p.Muted), new Point(0, y0));
                var cw = (w - gap * (cols - 1)) / cols; var ch = (blockH - labelH - gap * 6) / 7;
                for (var c = 0; c < cols; c++)
                    for (var r = 0; r < 7; r++)
                    {
                        var day = first.AddDays(c * 7 + r);
                        if (day < from || day > to || !map.TryGetValue(day, out var v)) continue;
                        ctx.DrawRectangle(Cell(v, max), null, new Rect(c * (cw + gap), y0 + labelH + r * (ch + gap), cw, ch), 3, 3);
                    }
            }
            // шкала «меньше … больше»
            var more = Label("больше", 13, p.Muted); var less = Label("меньше", 13, p.Muted);
            var x = w - more.Width;
            ctx.DrawText(more, new Point(x, h - legendH + 4));
            foreach (var o in new[] { 1.0, 0.6, 0.35, 0.1 })
            {
                x -= 20;
                ctx.DrawRectangle(new SolidColorBrush(p.AccentColor, o), null, new Rect(x, h - legendH + 5, 14, 14), 3, 3);
            }
            ctx.DrawText(less, new Point(x - 8 - less.Width, h - legendH + 4));
        }

        void Months(DrawingContext ctx)
        {
            var w = Bounds.Width; var h = Bounds.Height;
            var map = days.ToDictionary(d => d.Day, d => d.Count);
            var max = Math.Max(1, days.Max(d => d.Count));
            var months = days.Select(d => new DateOnly(d.Day.Year, d.Day.Month, 1)).Distinct().ToList();
            const double gapM = 22, labelH = 24, gap = 4;
            var mw = (w - gapM * (months.Count - 1)) / months.Count;
            var cw = (mw - gap * 6) / 7; var ch = (h - labelH - gap * 5) / 6;
            for (var m = 0; m < months.Count; m++)
            {
                var x0 = m * (mw + gapM);
                var mo = months[m];
                ctx.DrawText(Label($"{MonthNames[mo.Month - 1]} {mo.Year}", 14, p.Muted), new Point(x0, 0));
                var pad = ((int)mo.DayOfWeek + 6) % 7;
                var dim = DateTime.DaysInMonth(mo.Year, mo.Month);
                for (var d = 1; d <= dim; d++)
                {
                    var i = pad + d - 1;
                    var rect = new Rect(x0 + i % 7 * (cw + gap), labelH + i / 7 * (ch + gap), cw, ch);
                    var day = new DateOnly(mo.Year, mo.Month, d);
                    var inPeriod = map.TryGetValue(day, out var v);
                    if (inPeriod) ctx.DrawRectangle(Cell(v, max), null, rect, 5, 5);
                    if (cw < 22) continue;   // 6-7 месяцев рядом: номер дня в клетку не влезает
                    var ink = !inPeriod ? p.Muted : Strength(v, max) > 0.55 ? Brushes.White : p.Text;   // на насыщенной клетке - белым в обеих темах
                    var num = Label(d.ToString(CultureInfo.InvariantCulture), 12, ink, FontWeight.SemiBold);
                    using (ctx.PushOpacity(inPeriod ? 0.85 : 0.45))
                        ctx.DrawText(num, new Point(rect.X + 6, rect.Y + 4));
                }
            }
        }
    }
}
