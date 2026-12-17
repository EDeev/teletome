using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Teletome.App.ViewModels;

namespace Teletome.App.Controls;

/* Кружок чата или плашка папки: буквы, значок или своя картинка на цвете. Одна и та же везде: список, шапка, «Информация»,
   избранное, окно «Изменить вид» */
public sealed class FaceView : Control
{
    public static readonly StyledProperty<Face?> FaceProperty = AvaloniaProperty.Register<FaceView, Face?>(nameof(Face));
    static FaceView() => AffectsRender<FaceView>(FaceProperty);
    public Face? Face { get => GetValue(FaceProperty); set => SetValue(FaceProperty, value); }

    static IBrush Tint(string a, string b) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse(a), 0), new GradientStop(Color.Parse(b), 1) },
    };

    /* Цвета на выбор - те же, что в макете (docs/design/folders) */
    public static readonly IBrush[] Palette =
    [
        Tint("#72D5FD", "#2A9EF1"), Tint("#FFCD6A", "#F29B4B"), Tint("#A0DE7E", "#48B95B"), Tint("#FF885E", "#F0526A"),
        Tint("#82B1FF", "#665FFF"), Tint("#E0A2F3", "#C45FDB"), Tint("#7D8D9B", "#56646F"), Tint("#4B5A68", "#2B3742"),
    ];

    /* Картинки вида маленькие (256 точек) и повторяются в нескольких местах */
    static readonly Dictionary<string, Bitmap?> images = [];

    static Bitmap? Load(string path)
    {
        if (images.TryGetValue(path, out var had)) return had;
        if (images.Count > 200) images.Clear();
        try { return images[path] = new Bitmap(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException) { return images[path] = null; }
    }

    public override void Render(DrawingContext ctx)
    {
        if (Face is not { } f) return;
        var side = Math.Min(Bounds.Width, Bounds.Height);
        if (side <= 0) return;
        var box = new Rect((Bounds.Width - side) / 2, (Bounds.Height - side) / 2, side, side);
        var radius = f.IsFolder ? side * 0.3 : side / 2;
        using var clip = ctx.PushClip(new RoundedRect(box, radius));
        if (f.ImagePath is { } path && Load(path) is { } image)
        {
            var (w, h) = (image.Size.Width, image.Size.Height);
            var k = Math.Min(w, h);
            ctx.DrawImage(image, new Rect((w - k) / 2, (h - k) / 2, k, k), box);
            return;
        }
        var fill = f.Look?.Color is { } c && c >= 0 && c < Palette.Length ? Palette[c]
            : f.IsFolder ? Palette[0] : Application.Current?.TryGetResource("Ava" + Math.Clamp(f.Color, 0, 6), null, out var b) == true ? b as IBrush : Palette[0];
        ctx.FillRectangle(fill ?? Palette[0], box);
        var icon = f.Look?.Icon is { } key && LookViewModel.IconKeys.Contains(key) ? key : f.IsFolder ? (f.IsExpanded ? "IcFolderOpen" : "IcFolder") : null;
        if (icon is not null && InfoViewModel.Icon(icon) is { } g)
        {
            var scale = side * 0.54 / 24;
            var at = box.Center - new Point(12 * scale, 12 * scale);
            using var move = ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(at.X, at.Y));
            ctx.DrawGeometry(null, new Pen(Brushes.White, 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
            return;
        }
        var text = new FormattedText(f.Initials, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Avalonia.Controls.Documents.TextElement.GetFontFamily(this), FontStyle.Normal, FontWeight.SemiBold), side * 0.37, Brushes.White);
        ctx.DrawText(text, new Point(box.Center.X - text.Width / 2, box.Center.Y - text.Height / 2));
    }
}

/* Папки в свёрнутом списке: за строкой полоса цвета каждой открытой папки, от самой папки до последнего её чата. Иначе не видно,
   какие кружки лежат в папке, а какие уже после неё */
public sealed class FolderBands : Control
{
    public static readonly StyledProperty<IReadOnlyList<FolderBand>?> BandsProperty = AvaloniaProperty.Register<FolderBands, IReadOnlyList<FolderBand>?>(nameof(Bands));
    static FolderBands() => AffectsRender<FolderBands>(BandsProperty);
    public IReadOnlyList<FolderBand>? Bands { get => GetValue(BandsProperty); set => SetValue(BandsProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        if (Bands is not { } bands) return;
        for (var i = 0; i < bands.Count; i++)
        {
            var b = bands[i];
            // вложенная папка - полоса внутри полосы; глубже трёх уже не сужается, кружку нужно место
            var inset = Math.Min(i, 3) * 3.0;
            var (top, bottom) = (b.Starts ? 1 + inset : 0, b.Ends ? 1 + inset : 0);
            var box = new Rect(inset, top, Math.Max(0, Bounds.Width - inset * 2), Math.Max(0, Bounds.Height - top - bottom));
            var (rt, rb) = (b.Starts ? 14 - inset : 0, b.Ends ? 14 - inset : 0);
            // ровный цвет, а не переход от светлого к тёмному: полоса рисуется построчно, и переход начинался бы заново в каждой
            var color = ((LinearGradientBrush)FaceView.Palette[Math.Clamp(b.Color, 0, FaceView.Palette.Length - 1)]).GradientStops[1].Color;
            ctx.DrawRectangle(new SolidColorBrush(color, 0.24), null, new RoundedRect(box, rt, rt, rb, rb));
        }
    }
}

/* Образец цвета в окне «Изменить вид» */
public sealed class Swatch : Control
{
    public static readonly StyledProperty<int> IndexProperty = AvaloniaProperty.Register<Swatch, int>(nameof(Index));
    static Swatch() => AffectsRender<Swatch>(IndexProperty);
    public int Index { get => GetValue(IndexProperty); set => SetValue(IndexProperty, value); }
    protected override Size MeasureOverride(Size available) { var w = double.IsFinite(available.Width) ? available.Width : 34; return new Size(w, w); }
    public override void Render(DrawingContext ctx) => ctx.DrawRectangle(FaceView.Palette[Math.Clamp(Index, 0, FaceView.Palette.Length - 1)], null, new Rect(Bounds.Size), 9, 9);
}

/* Отступ вложенной строки с тонкими линиями папок */
public sealed class TreeLines : Control
{
    public const double Step = 22;
    public static readonly StyledProperty<int> DepthProperty = AvaloniaProperty.Register<TreeLines, int>(nameof(Depth));
    public static readonly StyledProperty<IBrush?> LineProperty = AvaloniaProperty.Register<TreeLines, IBrush?>(nameof(Line));
    static TreeLines() { AffectsMeasure<TreeLines>(DepthProperty); AffectsRender<TreeLines>(DepthProperty, LineProperty); }
    public int Depth { get => GetValue(DepthProperty); set => SetValue(DepthProperty, value); }
    public IBrush? Line { get => GetValue(LineProperty); set => SetValue(LineProperty, value); }

    /* Глубже пяти уровней отступ не растёт: имя должно помещаться */
    int Shown => Math.Min(Depth, 5);
    protected override Size MeasureOverride(Size availableSize) => new(Shown * Step, 0);
    public override void Render(DrawingContext ctx)
    {
        if (Line is null) return;
        for (var i = 0; i < Shown; i++) ctx.FillRectangle(Line, new Rect(i * Step + 14, -1, 1.5, Bounds.Height + 2));
    }
}
