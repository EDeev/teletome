using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Layout;

namespace Teletome.App;

public static class Conv
{
    /* Свои сообщения — справа */
    public static readonly IValueConverter OutAlign = new FuncValueConverter<bool, HorizontalAlignment>(o => o ? HorizontalAlignment.Right : HorizontalAlignment.Left);

    /* CalendarDatePicker работает с DateTime?, поиск — с DateTimeOffset? */
    public static readonly IValueConverter DateOffset = new FuncValueConverter<DateTimeOffset?, DateTime?>(
        d => d?.DateTime, d => d is { } x ? new DateTimeOffset(x) : null);

    /* Стикер и кружок — без пузыря */
    public static readonly IValueConverter IsBareMedia = new FuncValueConverter<object?, bool>(m => m is ViewModels.PictureVm { IsSticker: true } or ViewModels.PictureVm { IsRound: true });

    public static readonly IValueConverter RoundCorner = new FuncValueConverter<bool, Avalonia.CornerRadius>(r => r ? new Avalonia.CornerRadius(100) : new Avalonia.CornerRadius(0));
    public static readonly IValueConverter Blur = new FuncValueConverter<bool, Avalonia.Media.IEffect?>(b => b ? new Avalonia.Media.BlurEffect { Radius = 24 } : null);
    public static readonly IValueConverter DayOpacity = new FuncValueConverter<bool, double>(h => h ? 1 : 0.45);

    /* Голосовое — треугольник «играть», аудио — нота */
    public static readonly IValueConverter AudioIcon = new FuncValueConverter<bool, Avalonia.Media.Geometry?>(voice =>
        Avalonia.Application.Current?.TryGetResource(voice ? "IcPlay" : "IcMusic", null, out var g) == true ? g as Avalonia.Media.Geometry : null);

    /* Облако слов: через одно — приглушённее, чтобы слова читались отдельно */
    public static readonly IValueConverter WordOpacity = new FuncValueConverter<bool, double>(a => a ? 1 : 0.7);

    public static readonly IValueConverter MissingIcon = new FuncValueConverter<bool, Avalonia.Media.Geometry?>(video =>
        Avalonia.Application.Current?.TryGetResource(video ? "IcPlay" : "IcImage", null, out var g) == true ? g as Avalonia.Media.Geometry : null);

    public static readonly IValueConverter CustomTip = new FuncValueConverter<bool, string?>(c => c ? "Своё эмодзи (премиум-реакция Telegram)" : null);

    /* Вертикальная полоса прокрутки идёт сверху вниз — у Track это «обратное» направление */
    public static readonly IValueConverter IsVertical = new FuncValueConverter<Avalonia.Layout.Orientation, bool>(o => o == Avalonia.Layout.Orientation.Vertical);

    /* Кнопка плеера: играет — «пауза», нет — «играть» */
    public static readonly IValueConverter PlayPause = new FuncValueConverter<bool, Avalonia.Media.Geometry?>(playing =>
        playing ? Avalonia.Media.Geometry.Parse("M7,5 H10.5 V19 H7 Z M13.5,5 H17 V19 H13.5 Z")
                : Avalonia.Application.Current?.TryGetResource("IcPlay", null, out var g) == true ? g as Avalonia.Media.Geometry : null);

    public static readonly IValueConverter GroupMargin = new FuncValueConverter<bool, Avalonia.Thickness>(start => start ? new Avalonia.Thickness(14, 7, 14, 1) : new Avalonia.Thickness(14, 1, 14, 1));

    /* Плитки сводки — поровну в одну строку (5 плиток — по 12/5 ≈ 2) */
    public static readonly IValueConverter KpiSpan = new FuncValueConverter<int, int>(n => n <= 0 ? 12 : Math.Max(2, 12 / n));

    /* Номер вкладки == параметр */
    /* Скорость голосового на кнопке: «1×», «1,5×», «2×» */
    public static readonly IValueConverter Speed = new FuncValueConverter<float, string>(r => r switch { >= 1.9f => "2×", >= 1.4f => "1,5×", _ => "1×" });

    /* Панель статистики во всю ширину при условии (календарь канала), иначе половинная */
    public static readonly IValueConverter FullIf = new FuncValueConverter<bool, int>(b => b ? 12 : 6);

    /* Карточка фильтров не выше экрана статистики */
    public static readonly IValueConverter FilterMax = new FuncValueConverter<double, double>(h => Math.Max(240, h - 140));

    /* Кнопка «играть» над кружком, который уже играет сам, почти прозрачна: он и так движется, а нажатие откроет его со звуком */
    public static readonly IValueConverter LiveFade = new FuncValueConverter<bool, double>(live => live ? 0.35 : 1);

    /* Календарь: день с сообщениями — жирный */
    public static readonly IValueConverter DayWeight = new FuncValueConverter<bool, Avalonia.Media.FontWeight>(b => b ? Avalonia.Media.FontWeight.SemiBold : Avalonia.Media.FontWeight.Normal);

    public static readonly IValueConverter TabIs = new TabConverter();

    sealed class TabConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is int i && int.TryParse(parameter as string, out var p) && i == p;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is true && int.TryParse(parameter as string, out var p) ? p : Avalonia.Data.BindingOperations.DoNothing;
    }
}
