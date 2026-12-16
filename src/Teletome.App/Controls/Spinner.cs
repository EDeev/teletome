using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;

namespace Teletome.App.Controls;

/* Кольцо загрузки: доля готового дугой (Value 0…1), а пока она неизвестна (меньше нуля) - короткая дуга по кругу. Кольцо
   вращается всё время. Вращает его поток отрисовки, поэтому оно не замирает, даже когда программа занята сборкой ленты */
public sealed class Spinner : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<Spinner, double>(nameof(Value), -1);
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<Spinner, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<Spinner, IBrush?>(nameof(Track));
    public static readonly StyledProperty<double> ThicknessProperty = AvaloniaProperty.Register<Spinner, double>(nameof(Thickness), 5);

    static Spinner() => AffectsRender<Spinner>(ValueProperty, FillProperty, TrackProperty, ThicknessProperty);

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public double Thickness { get => GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Spin(); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) Spin();
    }

    void Spin()
    {
        if (ElementComposition.GetElementVisual(this) is not { } visual || Bounds.Width <= 0) return;
        visual.CenterPoint = new Vector3D(Bounds.Width / 2, Bounds.Height / 2, 0);
        var turn = visual.Compositor.CreateScalarKeyFrameAnimation();
        turn.InsertKeyFrame(0, 0f);
        turn.InsertKeyFrame(1, MathF.Tau, new Avalonia.Animation.Easings.LinearEasing());
        turn.Duration = TimeSpan.FromSeconds(1.4);
        turn.IterationBehavior = AnimationIterationBehavior.Forever;
        visual.StartAnimation("RotationAngle", turn);
    }

    public override void Render(DrawingContext ctx)
    {
        var r = (Math.Min(Bounds.Width, Bounds.Height) - Thickness) / 2;
        if (r <= 0) return;
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
        if (Track is { } t) ctx.DrawEllipse(null, new Pen(t, Thickness), c, r, r);
        if (Fill is not { } f) return;
        var pen = new Pen(f, Thickness, lineCap: PenLineCap.Round);
        var part = Value < 0 ? 0.22 : Math.Max(0.04, Value);
        if (part >= 0.999) { ctx.DrawEllipse(null, pen, c, r, r); return; }
        var end = part * Math.Tau;
        var g = new StreamGeometry();
        using (var o = g.Open())
        {
            o.BeginFigure(new Point(c.X, c.Y - r), false);
            o.ArcTo(new Point(c.X + r * Math.Sin(end), c.Y - r * Math.Cos(end)), new Size(r, r), 0, part > 0.5, SweepDirection.Clockwise);
            o.EndFigure(false);
        }
        ctx.DrawGeometry(null, pen, g);
    }
}
