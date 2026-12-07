using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Teletome.App.Views;

/* Знак Teletome — «Стопка выгрузок» (утверждён 04.12.2026): три пузыря друг за другом на синей плашке — несколько
   выгрузок одного чата, склеенных в одну. Исходник и иконки — docs/design/logo/ (teletome.svg, render.py); координаты
   здесь те же, что в SVG (поле 120 × 120) */
public sealed class Logo : Control
{
    static readonly Geometry Front = Geometry.Parse("M32,46 H84 A14,14 0 0 1 98,60 V82 A14,14 0 0 1 84,96 H46 L28,106 V95 A14,14 0 0 1 18,82 V60 A14,14 0 0 1 32,46 Z");
    static readonly IBrush Tile = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#5EB5F7"), 0), new GradientStop(Color.Parse("#2A8BE0"), 1) },
    };
    static readonly IBrush Back = new SolidColorBrush(Colors.White, 0.35);
    static readonly IBrush Middle = new SolidColorBrush(Colors.White, 0.6);
    static readonly IBrush Dot = new SolidColorBrush(Color.Parse("#2A8BE0"));

    public override void Render(DrawingContext ctx)
    {
        var k = Math.Min(Bounds.Width, Bounds.Height) / 120;
        using var _ = ctx.PushTransform(Matrix.CreateScale(k, k));
        ctx.DrawRectangle(Tile, null, new Rect(0, 0, 120, 120), 28, 28);
        ctx.DrawRectangle(Back, null, new Rect(34, 18, 66, 44), 14, 14);
        ctx.DrawRectangle(Middle, null, new Rect(26, 32, 66, 44), 14, 14);
        ctx.DrawGeometry(Brushes.White, null, Front);
        foreach (var x in new[] { 42, 58, 74 }) ctx.DrawEllipse(Dot, null, new Point(x, 71), 5, 5);
    }
}
