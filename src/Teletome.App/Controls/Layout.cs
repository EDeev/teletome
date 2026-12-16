using Avalonia;
using Avalonia.Controls;

namespace Teletome.App.Controls;

/* Занять всю доступную ширину (до MaxWidth родителя), если IsOn: посты канала - ровной колонкой, но на узком экране уже,
   а не шире экрана. HorizontalAlignment=Stretch для этого не годится: с MaxWidth он ставит пузырь по центру */
public sealed class FillWidth : Decorator
{
    public static readonly StyledProperty<bool> IsOnProperty = AvaloniaProperty.Register<FillWidth, bool>(nameof(IsOn));
    /* Не уже этого, если место есть: MinWidth на узком экране вылез бы за край */
    public static readonly StyledProperty<double> LeastProperty = AvaloniaProperty.Register<FillWidth, double>(nameof(Least));
    static FillWidth() => AffectsMeasure<FillWidth>(IsOnProperty, LeastProperty);
    public bool IsOn { get => GetValue(IsOnProperty); set => SetValue(IsOnProperty, value); }
    public double Least { get => GetValue(LeastProperty); set => SetValue(LeastProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        var size = base.MeasureOverride(available);
        if (IsOn && double.IsFinite(available.Width)) return size.WithWidth(available.Width);
        return size.WithWidth(Math.Max(size.Width, Math.Min(Least, available.Width)));
    }
}

/* Квадрат по ширине места: плитки фото в разделах медиа */
public sealed class SquareBox : Panel
{
    protected override Size MeasureOverride(Size available)
    {
        var side = double.IsFinite(available.Width) ? available.Width : 104;
        foreach (var c in Children) c.Measure(new Size(side, side));
        return new Size(side, side);
    }
}

/* Картинка известного размера: если места по ширине меньше, уменьшается целиком, с сохранением пропорций */
public sealed class FitBox : Panel
{
    public static readonly StyledProperty<double> BoxWidthProperty = AvaloniaProperty.Register<FitBox, double>(nameof(BoxWidth));
    public static readonly StyledProperty<double> BoxHeightProperty = AvaloniaProperty.Register<FitBox, double>(nameof(BoxHeight));
    static FitBox() => AffectsMeasure<FitBox>(BoxWidthProperty, BoxHeightProperty);
    public double BoxWidth { get => GetValue(BoxWidthProperty); set => SetValue(BoxWidthProperty, value); }
    public double BoxHeight { get => GetValue(BoxHeightProperty); set => SetValue(BoxHeightProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        var k = BoxWidth > 0 ? Math.Min(1, available.Width / BoxWidth) : 1;
        var size = new Size(BoxWidth * k, BoxHeight * k);
        foreach (var c in Children) c.Measure(size);
        return size;
    }
}
