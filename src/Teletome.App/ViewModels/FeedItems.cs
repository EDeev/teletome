using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.ViewModels;

/* Строка ленты: плашка дня, служебное сообщение или пузырь */
public abstract class FeedItem : ObservableObject
{
    /* Номер сообщения в чате (Message.Index), к которому относится строка; у плашки дня — первого сообщения дня */
    public required int MessageIndex { get; init; }
}

public sealed class DayItem : FeedItem
{
    public required string Title { get; init; }
}

/* Плашка склейки: стык экспортов (Seam) или пропуск, которого нет ни в одном экспорте (Hole) */
public sealed class NoteItem : FeedItem
{
    public required string Text { get; init; }
    public bool IsHole { get; init; }
}

public sealed partial class ServiceItem : FeedItem
{
    public required string Text { get; init; }
    [ObservableProperty] public partial bool IsTarget { get; set; }
}

/* Аватар: инициалы и номер цвета (0–6) */
public sealed record Avatar(string Initials, int Color);

/* Пузырь сообщения. Положение в группе (подряд от одного автора) решает, показывать ли имя, аватар и «хвостик» */
public sealed partial class MessageItem : FeedItem
{
    public required Message Message { get; init; }
    public required ChatViewModel Owner { get; init; }
    public bool IsOut { get; init; }
    public bool ShowName { get; init; }

    /* Первое в серии одного автора: перед ним зазор побольше, внутри серии — маленький (как в Telegram) */
    public bool GroupStart { get; init; }
    public bool ShowAvatar { get; init; }
    public bool AvatarSpace { get; init; }
    public bool Tail { get; init; }
    public string AuthorName => Message.Author?.Name ?? "—";
    public int NameColor => Message.Author?.ColorIndex ?? 5;
    public Avatar? Avatar => Message.Author is { } a ? new Avatar(a.Initials, a.ColorIndex) : null;
    public string Time { get; init; } = "";

    /* Подпись в канале и «изменено» — рядом со временем */
    public string MetaText => (Message.Edited is not null ? "изменено " : "") + (Message.Signature is { } s ? s + ", " : "") + Time;

    /* Невидимый хвост текста под время (и галочки у своих) — чтобы время не наезжало на последнюю строку */
    public string MetaSpacer => MetaText + (IsOut ? "\u2002\u2002\u2002" : "");

    public string? Forwarded => Message.ForwardedFrom;
    public string? ViaBot => Message.ViaBot is { } b ? "через @" + b.TrimStart('@') : null;
    public ReplyPreview? Reply { get; init; }
    public IReadOnlyList<TextSpan> Spans => Message.Text.Spans;
    public bool HasText => !Message.Text.IsEmpty;
    public IReadOnlyList<ReactionChip> Reactions { get; init; } = [];
    public bool HasReactions => Reactions.Count > 0;
    public IReadOnlyList<IReadOnlyList<InlineButton>> Buttons => Message.Buttons;
    public bool HasButtons => Message.Buttons.Count > 0;
    public MediaVm? Media { get; init; }

    /* Ширина пузыря - не больше этой: у фото и видео по картинке (подпись переносится по её ширине). Посты канала идут ровной
       колонкой: занимают всю эту ширину (FillWidth), а на узком экране - сколько есть */
    public double BubbleMaxWidth { get; init; } = 480;
    public bool FillWidth { get; init; }

    // ---- меню сообщения: что под указателем в момент открытия ----

    [ObservableProperty] public partial string? SelectedText { get; set; }
    [ObservableProperty] public partial string? PressedLink { get; set; }

    /* Текст, как он виден сейчас: закрытый скрытый текст в нём заменён пометкой */
    public string? VisibleText { get; set; }

    /* Клавиши у пунктов меню; на телефоне клавиатуры нет, и подсказка ни к чему */
    public Avalonia.Input.KeyGesture? KeyD => Views.Device.HasKeyboard ? new(Avalonia.Input.Key.D, Avalonia.Input.KeyModifiers.Control) : null;
    public Avalonia.Input.KeyGesture? KeyC => Views.Device.HasKeyboard ? new(Avalonia.Input.Key.C, Avalonia.Input.KeyModifiers.Control) : null;

    /* Что ещё можно скопировать из вложения: имя файла, телефон, адрес. Само вложение - кнопка, текст в ней не выделить */
    public string? CopyExtra => Media switch
    {
        FileVm f => f.Name,
        AudioVm { IsVoice: false } a => a.Title,
        ContactVm c => string.Join(", ", new[] { c.Name, c.Phone }.Where(x => !string.IsNullOrEmpty(x))),
        LocationVm l => l.Address is { Length: > 0 } ad ? $"{l.Title}, {ad}" : l.Title,
        _ => null,
    };
    public string CopyExtraTitle => Media switch
    {
        ContactVm => "Копировать контакт",
        LocationVm => "Копировать адрес",
        AudioVm => "Копировать название",
        _ => "Копировать имя файла",
    };

    /* Подсветка найденного: места в тексте; Current — текущее совпадение (ярче) */
    [ObservableProperty] public partial IReadOnlyList<(int Start, int Length)> Highlights { get; set; } = [];
    [ObservableProperty] public partial bool IsCurrentHit { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(FavoriteTitle))] public partial bool IsFavorite { get; set; }
    public string FavoriteTitle => IsFavorite ? "Убрать из избранного" : "В избранное";

    /* Сообщение, к которому только что перешли (по ответу, из поиска, из медиа) — мигает подложкой */
    [ObservableProperty] public partial bool IsTarget { get; set; }
}

public sealed record ReplyPreview(string Author, string Text, int Color, int MessageIndex);

/* Реакция: обычное эмодзи или «своё» (премиум) — файлом-стикером из выгрузки */
public sealed partial class ReactionChip : ObservableObject, Teletome.App.Controls.ILazyLoad
{
    public required string Emoji { get; init; }
    public required int Count { get; init; }
    public MediaFile? File { get; init; }
    public ChatViewModel? Owner { get; init; }
    public string CountText => Count.ToString("N0", CultureInfo.GetCultureInfo("ru-RU"));
    public bool IsCustom => File is not null;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowEmoji))] public partial Bitmap? Image { get; set; }
    public bool ShowEmoji => Image is null;
    bool started;

    public async void EnsureLoaded()
    {
        if (started || File is null || Owner is null) return;
        started = true;
        Image = await Owner.Images.LoadReactionAsync(Owner.Chat, File);
    }

    public void Release() { }   // значок 40 точек - держать дешевле, чем читать заново
}

/* Вложение пузыря: от вида зависит, как оно нарисовано */
public abstract partial class MediaVm : ObservableObject
{
    public required MediaMessage? Source { get; init; }
}

/* Фото, видео, кружок, GIF, стикер — картинка (у видео — миниатюра), загружается, когда пузырь виден */
public sealed partial class PictureVm : MediaVm, Teletome.App.Controls.ILazyLoad
{
    public required ChatViewModel Owner { get; init; }
    public required MediaFile? File { get; init; }
    public required double DisplayWidth { get; init; }
    public required double DisplayHeight { get; init; }
    public bool IsVideo { get; init; }
    public bool IsRound { get; init; }
    public bool IsSticker { get; init; }
    public bool Spoiler { get; init; }
    public string? Badge { get; init; }
    public bool IsMissing => Source?.File.IsMissing == true;
    public bool ShowPlay => IsVideo && !IsMissing;

    /* Что не так с файлом — для заглушки: название, длительность, размер и почему его нет */
    public string MissingTitle => (Source?.FileName ?? Source?.KindTitle ?? "Файл") +
        string.Concat(new[] { Source?.DurationSeconds is { } d ? Duration.Format(d) : null, Source?.File.Size is { } s ? Plural.Size(s) : null }
            .Where(x => x is not null).Select(x => " · " + x));
    public string MissingText => Source?.File.MissingReason switch
    {
        "файл больше предела, заданного при экспорте" => "Не сохранён в выгрузке: при экспорте был задан предел размера файла",
        "файлы этого типа не выбраны при экспорте" => "Не сохранён в выгрузке: этот вид файлов не выбрали при экспорте",
        _ => "Не сохранён в выгрузке",
    };
    int load;   // 0 - не грузилось; номер загрузки, чтобы запоздавшая картинка не вернулась в уже спрятанный пузырь

    [ObservableProperty] public partial Bitmap? Image { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsBlurred))] public partial bool Revealed { get; set; }

    /* Кружок или GIF играет сам без звука, пока на экране (настройка): текущий кадр поверх миниатюры */
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsLive))] public partial Bitmap? Live { get; set; }
    public bool IsLive => Live is not null;
    public bool CanAutoplay => (IsRound || Source?.Kind == MessageKind.Animation) && !IsMissing && !IsBlurred;

    /* Медиа под спойлером размыто до первого нажатия */
    public bool IsBlurred => Spoiler && !Revealed;

    public async void EnsureLoaded()
    {
        if (load != 0) return;
        var mine = load = ++Teletome.App.Controls.Lazy.Counter;
        var image = await Owner.Images.LoadAsync(Owner.Chat, File, (int)Math.Ceiling(DisplayWidth * 1.5));
        if (load == mine) Image = image;
    }

    public void Release() { load = 0; Image = null; }
}

/* Голосовое и аудио: кнопка, волна (из номера сообщения — в экспорте её нет), длительность */
public sealed partial class AudioVm : MediaVm
{
    /* Играет ли сейчас (встроенный плеер) и сколько проиграно 0…1 — для кнопки и волны */
    [ObservableProperty] public partial bool IsPlaying { get; set; }
    [ObservableProperty] public partial double Progress { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Line))] public partial string? Elapsed { get; set; }

    /* Подпись под волной: «0:04 · 8,6 КБ», во время проигрывания — «0:03 / 0:04» */
    public string Line => IsVoice
        ? (Elapsed is null ? $"{Title} · {Subtitle}" : $"{Elapsed} / {Title}")
        : (Elapsed is null ? Subtitle : $"{Elapsed} · {Subtitle}");

    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public bool IsVoice { get; init; }
    public IReadOnlyList<double> Wave { get; init; } = [];
    public bool IsMissing => Source?.File.IsMissing == true;
}

public sealed class FileVm : MediaVm
{
    public required string Name { get; init; }
    public required string Info { get; init; }
    public bool IsMissing { get; init; }
}

public sealed class PollVm : MediaVm
{
    public required Poll Poll { get; init; }
    /* Telegram сохраняет голоса по вариантам только если автор выгрузки сам голосовал — иначе у всех вариантов 0 */
    public bool HasResults => Poll.Answers.Sum(a => a.Voters) > 0;
    public string Status => (Poll.Closed ? "Опрос завершён" : "Опрос") + " · " + Plural.Votes(Poll.TotalVoters) +
                            (HasResults ? "" : " · результаты по вариантам не сохранены в выгрузке");
    public IReadOnlyList<PollRow> Rows => Poll.Answers.Select(a => new PollRow(a.Text, Poll.Share(a), a.Chosen, HasResults)).ToList();
}

public sealed record PollRow(string Text, double Share, bool Chosen, bool HasResults)
{
    public string Percent => $"{Math.Round(Share * 100):0}%";
    public double BarShare => Math.Max(0.02, Share);
}

public sealed class LocationVm : MediaVm
{
    public required string Title { get; init; }
    public string? Address { get; init; }
    public required string Url { get; init; }
}

public sealed class ContactVm : MediaVm
{
    public required string Name { get; init; }
    public string? Phone { get; init; }
    public required Avatar Avatar { get; init; }
}

public static class Plural
{
    public static string Of(int n, string one, string few, string many) => $"{n.ToString("N0", CultureInfo.GetCultureInfo("ru-RU"))} {Word(n, one, few, many)}";

    /* Только слово в нужной форме: «файл», «файла», «файлов» */
    public static string Word(int n, string one, string few, string many)
    {
        var a = Math.Abs(n) % 100;
        return a is >= 11 and <= 14 ? many : (a % 10) switch { 1 => one, >= 2 and <= 4 => few, _ => many };
    }

    public static string Votes(int n) => Of(n, "голос", "голоса", "голосов");
    public static string Messages(int n) => Of(n, "сообщение", "сообщения", "сообщений");
    public static string Members(int n) => Of(n, "участник", "участника", "участников");

    public static string Size(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} Б",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} КБ",
        < 1024L * 1024 * 1024 => $"{bytes / 1024.0 / 1024:0.#} МБ",
        _ => $"{bytes / 1024.0 / 1024 / 1024:0.##} ГБ",
    };
}
