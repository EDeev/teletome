using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Teletome.App.ViewModels;

namespace Teletome.App.Controls;

/* Цвет по номеру 0–6 из ресурсов темы (Name0…, Ava0…): при смене темы цвет меняется сам */
public static class Paint
{
    public static readonly AttachedProperty<int> NameColorProperty = AvaloniaProperty.RegisterAttached<TextBlock, int>("NameColor", typeof(Paint), -1);
    public static readonly AttachedProperty<int> AvatarColorProperty = AvaloniaProperty.RegisterAttached<Border, int>("AvatarColor", typeof(Paint), -1);
    public static readonly AttachedProperty<int> AccentColorProperty = AvaloniaProperty.RegisterAttached<Border, int>("AccentColor", typeof(Paint), -1);

    static Paint()
    {
        NameColorProperty.Changed.AddClassHandler<TextBlock>((t, e) => Bind(t, TextBlock.ForegroundProperty, "Name", (int)e.NewValue!));
        AvatarColorProperty.Changed.AddClassHandler<Border>((b, e) => Bind(b, Border.BackgroundProperty, "Ava", (int)e.NewValue!));
        AccentColorProperty.Changed.AddClassHandler<Border>((b, e) => Bind(b, Border.BorderBrushProperty, "Name", (int)e.NewValue!));
    }

    public static void SetNameColor(TextBlock t, int v) => t.SetValue(NameColorProperty, v);
    public static int GetNameColor(TextBlock t) => t.GetValue(NameColorProperty);
    public static void SetAvatarColor(Border b, int v) => b.SetValue(AvatarColorProperty, v);
    public static int GetAvatarColor(Border b) => b.GetValue(AvatarColorProperty);
    public static void SetAccentColor(Border b, int v) => b.SetValue(AccentColorProperty, v);
    public static int GetAccentColor(Border b) => b.GetValue(AccentColorProperty);

    static void Bind(StyledElement target, AvaloniaProperty property, string prefix, int index)
    {
        if (index < 0) return;
        target[!property] = target.GetResourceObservable(prefix + Math.Clamp(index, 0, 6)).ToBinding();
    }
}

/* Узор фона ленты: заливка темы (Wall) и россыпь точек (WallDot) — как в макете */
public sealed class Wallpaper : Control
{
    public static readonly StyledProperty<IBrush?> BackgroundProperty = Border.BackgroundProperty.AddOwner<Wallpaper>();
    public static readonly StyledProperty<IBrush?> DotsProperty = AvaloniaProperty.Register<Wallpaper, IBrush?>(nameof(Dots));
    public static readonly StyledProperty<bool> PatternProperty = AvaloniaProperty.Register<Wallpaper, bool>(nameof(Pattern), true);

    static Wallpaper() => AffectsRender<Wallpaper>(BackgroundProperty, DotsProperty, PatternProperty);

    public IBrush? Background { get => GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }
    public IBrush? Dots { get => GetValue(DotsProperty); set => SetValue(DotsProperty, value); }
    public bool Pattern { get => GetValue(PatternProperty); set => SetValue(PatternProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        if (Background is { } bg) ctx.FillRectangle(bg, r);
        if (!Pattern || Dots is null) return;
        for (var y = 0.0; y < r.Height + 100; y += 100)
            for (var x = 0.0; x < r.Width + 90; x += 90)
            {
                ctx.DrawEllipse(Dots, null, new Point(x + 20, y + 20), 3, 3);
                ctx.DrawEllipse(Dots, null, new Point(x + 60, y + 50), 2, 2);
                ctx.DrawEllipse(Dots, null, new Point(x + 40, y + 80), 4, 4);
            }
    }
}

/* Шкала по неделям внизу ленты: столбики — число сообщений, текущая неделя ярче, щелчок — переход к неделе */
public sealed class WeekBars : Control
{
    public static readonly StyledProperty<IReadOnlyList<ChatViewModel.Week>?> WeeksProperty =
        AvaloniaProperty.Register<WeekBars, IReadOnlyList<ChatViewModel.Week>?>(nameof(Weeks));
    public static readonly StyledProperty<int> CurrentProperty = AvaloniaProperty.Register<WeekBars, int>(nameof(Current), -1);
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<WeekBars, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<ICommand?> CommandProperty = AvaloniaProperty.Register<WeekBars, ICommand?>(nameof(Command));
    int hover = -1;

    static WeekBars() => AffectsRender<WeekBars>(WeeksProperty, CurrentProperty, FillProperty);

    public IReadOnlyList<ChatViewModel.Week>? Weeks { get => GetValue(WeeksProperty); set => SetValue(WeeksProperty, value); }
    public int Current { get => GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public ICommand? Command { get => GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public WeekBars() => Cursor = new Cursor(StandardCursorType.Hand);

    int At(Point p) => Weeks is { Count: > 0 } w ? Math.Clamp((int)(p.X / Bounds.Width * w.Count), 0, w.Count - 1) : -1;

    public override void Render(DrawingContext ctx)
    {
        if (Weeks is not { Count: > 0 } weeks || Fill is null) return;
        var max = Math.Max(1, weeks.Max(w => w.Count));
        var slot = Bounds.Width / weeks.Count;
        var gap = Math.Min(2, slot * 0.25);
        for (var i = 0; i < weeks.Count; i++)
        {
            var h = weeks[i].Count == 0 ? 0 : 3 + (Bounds.Height - 3) * weeks[i].Count / max;
            var rect = new Rect(i * slot + gap / 2, Bounds.Height - h, Math.Max(1, slot - gap), h);
            using (ctx.PushOpacity(i == Current ? 0.95 : i == hover ? 0.6 : 0.28))
                ctx.DrawRectangle(Fill, null, rect, Math.Min(2, slot / 3), Math.Min(2, slot / 3));
        }
        if (Current >= 0 && Current < weeks.Count)
            ctx.FillRectangle(Fill, new Rect(Current * slot + slot / 2 - 1, -4, 2, Bounds.Height + 4));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var i = At(e.GetPosition(this));
        if (i == hover) return;
        hover = i;
        if (Weeks is { } w && i >= 0) ToolTip.SetTip(this, $"неделя с {w[i].Start:dd.MM.yyyy}: {Plural.Messages(w[i].Count)}");
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        hover = -1;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var i = At(e.GetPosition(this));
        if (i >= 0 && Command?.CanExecute(i) == true) Command.Execute(i);
    }
}

/* Волна голосового сообщения */
public sealed class Waveform : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty = AvaloniaProperty.Register<Waveform, IReadOnlyList<double>?>(nameof(Values));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<Waveform, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<double> ProgressProperty = AvaloniaProperty.Register<Waveform, double>(nameof(Progress));

    static Waveform() => AffectsRender<Waveform>(ValuesProperty, FillProperty, ProgressProperty);

    /* Проиграно 0…1 — эта часть волны ярче */
    public double Progress { get => GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }

    public IReadOnlyList<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }

    /* Столбик и промежуток - 5 точек; на узком экране волна сжимается */
    protected override Size MeasureOverride(Size availableSize) => new(Math.Min((Values?.Count ?? 0) * 5, availableSize.Width), 26);

    public override void Render(DrawingContext ctx)
    {
        if (Values is not { } v || Fill is null) return;
        var played = (int)Math.Round(Progress * v.Count);
        var step = Math.Min(5, Bounds.Width / Math.Max(1, v.Count));
        for (var i = 0; i < v.Count; i++)
        {
            var h = Math.Max(3, v[i] * Bounds.Height);
            using (ctx.PushOpacity(i < played ? 1 : 0.45))
                ctx.DrawRectangle(Fill, null, new Rect(i * step, (Bounds.Height - h) / 2, step * 0.6, h), 1.5, 1.5);
        }
    }
}

/* Картинка грузится, когда её строка появилась на экране (лента и разделы медиа виртуализированы), и отпускается, когда
   строка ушла: иначе в памяти остались бы все фото, которые пролистали. Недавние держит ImageCache - назад листается сразу */
public interface ILazyLoad
{
    void EnsureLoaded();
    void Release();
}

public static class Lazy
{
    public static readonly AttachedProperty<bool> LoadProperty = AvaloniaProperty.RegisterAttached<Control, bool>("Load", typeof(Lazy));

    static Lazy()
    {
        LoadProperty.Changed.AddClassHandler<Control>((c, e) =>
        {
            if (e.NewValue is not true) return;
            ILazyLoad? shown = null;
            void Show(ILazyLoad? next)
            {
                if (ReferenceEquals(shown, next)) return;
                shown?.Release();
                shown = next;
                next?.EnsureLoaded();
            }
            c.AttachedToVisualTree += (_, _) => Show(c.DataContext as ILazyLoad);
            c.DetachedFromVisualTree += (_, _) => Show(null);
            c.DataContextChanged += (_, _) => { if (c.IsAttachedToVisualTree()) Show(c.DataContext as ILazyLoad); };
        });

        NearProperty.Changed.AddClassHandler<Control>((c, e) =>
        {
            if (e.NewValue is not true) return;
            ILazyLoad? shown = null;
            void Show(ILazyLoad? next)
            {
                if (ReferenceEquals(shown, next)) return;
                shown?.Release();
                shown = next;
                next?.EnsureLoaded();
            }
            c.EffectiveViewportChanged += (_, v) => Show(c.IsEffectivelyVisible && v.EffectiveViewport.Inflate(600).Intersects(new Rect(c.Bounds.Size)) ? c.DataContext as ILazyLoad : null);
            c.DetachedFromVisualTree += (_, _) => Show(null);
        });
    }

    /* То же для списка, где созданы все строки сразу: картинка живёт, пока строка не дальше 600 точек от экрана */
    public static readonly AttachedProperty<bool> NearProperty = AvaloniaProperty.RegisterAttached<Control, bool>("Near", typeof(Lazy));
    public static void SetNear(Control c, bool v) => c.SetValue(NearProperty, v);
    public static bool GetNear(Control c) => c.GetValue(NearProperty);

    /* Номера загрузок картинок; только из потока окна */
    internal static int Counter;

    public static void SetLoad(Control c, bool v) => c.SetValue(LoadProperty, v);
    public static bool GetLoad(Control c) => c.GetValue(LoadProperty);
}
