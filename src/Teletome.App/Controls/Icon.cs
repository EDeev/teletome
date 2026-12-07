using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Teletome.App.Controls;

/* Значок из макета: контур в поле 24×24, рисуется обводкой цветом Foreground (как stroke в SVG макета). Размер — Width/Height */
public sealed class Icon : Control
{
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<Icon, Geometry?>(nameof(Data));
    public static readonly StyledProperty<IBrush?> ForegroundProperty = Avalonia.Controls.Documents.TextElement.ForegroundProperty.AddOwner<Icon>();
    public static readonly StyledProperty<double> StrokeThicknessProperty = AvaloniaProperty.Register<Icon, double>(nameof(StrokeThickness), 1.8);
    public static readonly StyledProperty<bool> FilledProperty = AvaloniaProperty.Register<Icon, bool>(nameof(Filled));

    static Icon() => AffectsRender<Icon>(DataProperty, ForegroundProperty, StrokeThicknessProperty, FilledProperty);

    public Icon()
    {
        Width = 22;
        Height = 22;
    }

    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

    /* Залить, а не обвести (треугольник «играть») */
    public bool Filled { get => GetValue(FilledProperty); set => SetValue(FilledProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (Data is null || Foreground is null) return;
        var k = Math.Min(Bounds.Width, Bounds.Height) / 24;
        var pen = Filled ? null : new Pen(Foreground, StrokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using (context.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation((Bounds.Width - 24 * k) / 2, (Bounds.Height - 24 * k) / 2)))
            context.DrawGeometry(Filled ? Foreground : null, pen, Data);
    }
}
