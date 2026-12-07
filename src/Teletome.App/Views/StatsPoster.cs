using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Teletome.App.ViewModels;

namespace Teletome.App.Views;

/* Статистика картинкой 16:9 (2560 × 1440, просьба владельца 07.12): сверху название чата, период и знак, ниже плитки
   сводки и шесть главных карточек сеткой 3 × 2. Карточки берутся с экрана готовыми, рисуются в двойном разрешении и
   ставятся на подложку своего цвета: карточка ниже ячейки не оставляет дыры, а выглядит чуть выше, как на доске.
   Цвета — текущей темы: картинка такая же, как экран */
public static class StatsPoster
{
    const double W = 1920, H = 1080, Pad = 48, Gap = 24;
    const double OutScale = 2560 / W;

    /* Порядок, в котором карточки идут на картинку; чего нет (канал, мало данных), заменяется следующими видимыми */
    static readonly string[] Preferred =
    [
        "Сообщения по неделям", "Постов по годам", "Когда пишут", "Во сколько публикуют", "Кто сколько пишет",
        "Календарь активности", "Реакции", "Частые слова", "Кто начинает разговор", "Что присылают",
    ];

    public static void Save(StatsView view, Panel board, StatsViewModel vm, Stream stream)
    {
        IBrush B(string key, string fallback) =>
            view.TryFindResource(key, view.ActualThemeVariant, out var v) && v is IBrush b ? b : new SolidColorBrush(Color.Parse(fallback));
        var bg2 = B("Bg2", "#F4F4F5");
        var card = B("Bg", "#FFFFFF");
        var text = B("Text", "#000000");
        var muted = B("Muted", "#6B7074");
        var accent = B("Accent", "#2871BA");

        var cards = PickCards(board, out var owner);

        var root = new Grid { Width = W, Height = H, Background = bg2 };
        var inner = new Grid { Margin = new Thickness(Pad), RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        root.Children.Add(inner);

        // шапка: «Статистика», название чата, период и участник; справа знак Teletome
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, Gap) };
        var titles = new StackPanel { Spacing = 2 };
        titles.Children.Add(new TextBlock { Text = vm.Title, FontSize = 18, Foreground = muted });
        titles.Children.Add(new TextBlock { Text = vm.Subtitle, FontSize = 34, FontWeight = FontWeight.Bold, Foreground = text, TextTrimming = TextTrimming.CharacterEllipsis });
        titles.Children.Add(new TextBlock
        {
            Text = vm.HeroTitle + (string.IsNullOrEmpty(vm.HeroSub) ? "" : " · " + vm.HeroSub), FontSize = 20, Foreground = muted,
        });
        head.Children.Add(titles);
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Top };
        brand.Children.Add(new Logo { Width = 44, Height = 44 });
        brand.Children.Add(new TextBlock { Text = "Teletome", FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = text, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(brand, 1);
        head.Children.Add(brand);
        inner.Children.Add(head);

        // плитки сводки — в один ряд, поровну
        var kpis = new UniformGrid { Rows = 1, Margin = new Thickness(-Gap / 2, 0, -Gap / 2, Gap) };
        foreach (var k in vm.Kpis)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = k.Value, FontSize = 30, FontWeight = FontWeight.Bold, Foreground = text });
            sp.Children.Add(new TextBlock { Text = k.Title, FontSize = 16, Foreground = muted });
            sp.Children.Add(new TextBlock { Text = k.Note, FontSize = 16, Foreground = muted, TextTrimming = TextTrimming.CharacterEllipsis });
            if (k.Delta is { } d) sp.Children.Add(new TextBlock { Text = d, FontSize = 15, Foreground = accent });
            kpis.Children.Add(new Border { Background = card, CornerRadius = new CornerRadius(16), Padding = new Thickness(20, 16), Margin = new Thickness(Gap / 2, 0), Child = sp });
        }
        Grid.SetRow(kpis, 1);
        inner.Children.Add(kpis);

        // карточки сеткой 3 × 2
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), RowDefinitions = new RowDefinitions("*,*"), Margin = new Thickness(-Gap / 2) };
        for (var i = 0; i < cards.Count && i < 6; i++)
        {
            var img = new Image { Source = cards[i], Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center };
            var cell = new Border { Background = card, CornerRadius = new CornerRadius(14), Margin = new Thickness(Gap / 2), ClipToBounds = true, Child = img };
            Grid.SetColumn(cell, i % 3);
            Grid.SetRow(cell, i / 3);
            grid.Children.Add(cell);
        }
        Grid.SetRow(grid, 2);
        inner.Children.Add(grid);

        root.Measure(new Size(W, H));
        root.Arrange(new Rect(0, 0, W, H));
        using var bmp = new RenderTargetBitmap(new PixelSize((int)(W * OutScale), (int)(H * OutScale)), new Vector(96 * OutScale, 96 * OutScale));
        bmp.Render(root);
        bmp.Save(stream, new PngBitmapEncoderOptions());
        owner?.Dispose();
    }

    /* Карточки доски: по названию из Preferred, недостающие — следующими видимыми по порядку. Доска рисуется целиком один
       раз в двойном разрешении, карточки вырезаются из неё по своим местам (у отдельной карточки внутри окна снимок выходит
       со сдвигом и лишним масштабом) */
    static List<IImage> PickCards(Panel board, out IDisposable? owner)
    {
        owner = null;
        var all = board.Children.OfType<Border>().Where(b => b.IsVisible && b.Classes.Contains("card") && b.Bounds.Width > 0)
            .Select(b => (Card: b, Title: b.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.Classes.Contains("h5"))?.Text ?? ""))
            // широкие панели (во всю ширину доски) в ячейке сетки мельчают; сравнение и так видно по шапке и плиткам сводки
            .Where(x => x.Title is not ("Каждый по неделям" or "Сравнение периодов"))
            .ToList();
        var chosen = Preferred.Select(t => all.FirstOrDefault(x => x.Title == t).Card).OfType<Border>().ToList();
        chosen.AddRange(all.Select(x => x.Card).Where(c => !chosen.Contains(c)));
        chosen = chosen.Take(6).ToList();
        if (chosen.Count == 0) return [];
        const double k = 2;
        var size = board.Bounds.Size;
        var whole = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(size.Width * k), (int)Math.Ceiling(size.Height * k)));
        // Render(visual) с повышенным dpi у элемента, уже стоящего в окне, рисует детей со сдвигом и лишним масштабом
        // (так и ломалась прежняя картинка); кисть VisualBrush в обычном dpi с растяжением вдвое рисует ровно
        using (var ctx = whole.CreateDrawingContext())
            ctx.DrawRectangle(new VisualBrush(board) { Stretch = Stretch.Fill, TileMode = TileMode.None }, null, new Rect(0, 0, size.Width * k, size.Height * k));
        owner = whole;
        return chosen.Select(c => (IImage)new CroppedBitmap(whole, new PixelRect((int)(c.Bounds.X * k), (int)(c.Bounds.Y * k),
            (int)(c.Bounds.Width * k), (int)(c.Bounds.Height * k)))).ToList();
    }
}
