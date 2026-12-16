namespace Teletome.Core.Model;

/* Что за сообщение — для фильтров, «Общих медиа» и статистики */
public enum MessageKind
{
    Text,
    Photo,
    Video,
    VideoNote,
    Voice,
    Audio,
    File,
    Sticker,
    Animation,
    Poll,
    Contact,
    Location,
    Game,
    Invoice,
    Giveaway,
    Service,
}

public sealed record Reaction(string Emoji, int Count, string? DocumentId = null)
{
    /* Своё эмодзи (custom_emoji) в экспорте — файл стикера; показываем как ⭐ с файлом, если он есть */
    public bool IsCustom => DocumentId is not null;
}

public sealed record InlineButton(string Text, string? Url);

/* Сообщение чата. Общее у всех — здесь, особенное — в наследниках: медиа, опрос, контакт, место, служебное */
public abstract class Message
{
    public required int Id { get; init; }
    public required DateTime Date { get; init; }
    public DateTime? Edited { get; internal set; }

    /* Время правки в Unix-секундах (абсолютное): выгрузки с разных компьютеров пишут местное время в разных часовых поясах,
       а выбор более поздней версии при склейке должен сравнивать одно и то же */
    internal long? EditedUnix { get; set; }

    /* Время отправки в Unix-секундах — для общего порядка склеенных выгрузок с компьютеров в разных часовых поясах */
    internal long? DateUnix { get; set; }
    public Participant? Author { get; internal set; }

    /* Подпись автора в канале («author»): канал пишет от своего имени, но под постом бывает имя */
    public string? Signature { get; internal set; }

    public int? ReplyToId { get; internal set; }
    public string? ForwardedFrom { get; internal set; }
    public string? ViaBot { get; internal set; }
    public FormattedText Text { get; internal set; } = FormattedText.Empty;
    public IReadOnlyList<Reaction> Reactions { get; internal set; } = [];
    public IReadOnlyList<IReadOnlyList<InlineButton>> Buttons { get; internal set; } = [];

    /* Номер в ленте (0, 1, 2…): по нему — переходы, виртуализация, закладки. Ставит загрузчик */
    public int Index { get; internal set; }

    /* Из какого экспорта (Chat.Sources) взята эта версия сообщения; у одного экспорта — всегда 0 */
    public int SourceIndex { get; internal set; }

    /* Сообщение, на которое это — ответ (если оно есть в экспорте) */
    public Message? ReplyTo { get; internal set; }

    public abstract MessageKind Kind { get; }
    public DateOnly Day => DateOnly.FromDateTime(Date);
    public bool IsService => Kind == MessageKind.Service;

    /* Короткое описание для списков, ответов и поиска: текст или «Фото», «Голосовое 0:12»… */
    public virtual string Preview => Text.IsEmpty ? KindTitle : Text.Plain;

    /* То же, но спрятанное под спойлером не раскрывается */
    public string SafePreview => Text.IsEmpty || Text.Masked == Text.Plain ? Preview : Preview.Replace(Text.Plain, Text.Masked, StringComparison.Ordinal);

    public string KindTitle => Kind switch
    {
        MessageKind.Text => "Сообщение",
        MessageKind.Photo => "Фото",
        MessageKind.Video => "Видео",
        MessageKind.VideoNote => "Видеосообщение",
        MessageKind.Voice => "Голосовое сообщение",
        MessageKind.Audio => "Аудио",
        MessageKind.File => "Файл",
        MessageKind.Sticker => "Стикер",
        MessageKind.Animation => "GIF",
        MessageKind.Poll => "Опрос",
        MessageKind.Contact => "Контакт",
        MessageKind.Location => "Место",
        MessageKind.Game => "Игра",
        MessageKind.Invoice => "Счёт",
        MessageKind.Giveaway => "Розыгрыш",
        _ => "Служебное сообщение",
    };
}

public sealed class TextMessage : Message
{
    public override MessageKind Kind => MessageKind.Text;
}

/* Сообщение с файлом: фото, видео, кружок, голосовое, аудио, документ, стикер, GIF */
public sealed class MediaMessage : Message
{
    public required MessageKind MediaKind { get; init; }
    MediaFile file = null!;
    MediaFile? thumbnail;

    public required MediaFile File { get => file; init => file = value; }
    public MediaFile? Thumbnail { get => thumbnail; init => thumbnail = value; }

    /* Склейка экспортов: файл (и миниатюра) берутся из другого источника, если в этом они не выгружены */
    internal void ReplaceFiles(MediaFile newFile, MediaFile? newThumbnail)
    {
        file = newFile;
        thumbnail = newThumbnail;
    }

    internal void SetSource(int source)
    {
        file = file with { Source = source };
        if (thumbnail is not null) thumbnail = thumbnail with { Source = source };
    }
    public string? FileName { get; init; }
    public string? MimeType { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public int? DurationSeconds { get; init; }
    public string? Performer { get; init; }
    public string? Title { get; init; }
    public string? StickerEmoji { get; init; }

    /* Медиа под спойлером: в ленте — размыто до нажатия */
    public bool Spoiler { get; init; }

    public override MessageKind Kind => MediaKind;

    public override string Preview
    {
        get
        {
            var what = MediaKind switch
            {
                MessageKind.File => FileName ?? "Файл",
                MessageKind.Audio when Title is not null => Performer is null ? Title : $"{Performer} — {Title}",
                MessageKind.Sticker when StickerEmoji is not null => $"Стикер {StickerEmoji}",
                _ => KindTitle,
            };
            if (DurationSeconds is { } d && MediaKind is MessageKind.Voice or MessageKind.VideoNote or MessageKind.Audio or MessageKind.Video)
                what += " " + Duration.Format(d);
            return Text.IsEmpty ? what : $"{what} · {Text.Plain}";
        }
    }
}

public sealed record PollAnswer(string Text, int Voters, bool Chosen);

public sealed record Poll(string Question, bool Closed, int TotalVoters, IReadOnlyList<PollAnswer> Answers)
{
    /* Доля голосов варианта, 0…1 (по сумме голосов вариантов: в опросе с несколькими ответами она больше числа голосовавших) */
    public double Share(PollAnswer a)
    {
        var sum = Answers.Sum(x => x.Voters);
        return sum == 0 ? 0 : (double)a.Voters / sum;
    }
}

public sealed class PollMessage : Message
{
    public required Poll Poll { get; init; }
    public override MessageKind Kind => MessageKind.Poll;
    public override string Preview => "Опрос: " + Poll.Question;
}

public sealed class ContactMessage : Message
{
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? Phone { get; init; }
    public override MessageKind Kind => MessageKind.Contact;
    public string FullName => string.Join(' ', new[] { FirstName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public override string Preview => $"Контакт: {FullName} {Phone}".Trim();
}

public sealed class LocationMessage : Message
{
    public required double Latitude { get; init; }
    public required double Longitude { get; init; }
    public string? PlaceName { get; init; }
    public string? Address { get; init; }
    public int? LivePeriodSeconds { get; init; }
    public override MessageKind Kind => MessageKind.Location;

    /* Ссылка на карту — открывается в браузере */
    public string MapUrl => FormattableString.Invariant($"https://www.openstreetmap.org/?mlat={Latitude:0.######}&mlon={Longitude:0.######}#map=16/{Latitude:0.######}/{Longitude:0.######}");

    public override string Preview => PlaceName ?? Address ?? (LivePeriodSeconds is null ? "Место" : "Трансляция геопозиции");
}

/* Игра, счёт, розыгрыш — в просмотре достаточно заголовка и текста */
public sealed class OtherMessage : Message
{
    public required MessageKind OtherKind { get; init; }
    public string? Title { get; init; }
    public override MessageKind Kind => OtherKind;
    public override string Preview => Title is null ? base.Preview : $"{KindTitle}: {Title}";
}

/* Служебное: создан чат, вступил, закрепил, переименовал… Описание словами — ServiceText */
public sealed class ServiceMessage : Message
{
    public required string Action { get; init; }
    public Participant? Actor { get; init; }
    public string? Title { get; init; }
    public IReadOnlyList<string> Members { get; init; } = [];
    public int? PinnedMessageId { get; init; }
    public int? DurationSeconds { get; init; }
    public string? DiscardReason { get; init; }
    public override MessageKind Kind => MessageKind.Service;
    public string Description => ServiceText.Describe(this);
    public override string Preview => Description;
}

public static class Duration
{
    /* 75 → «1:15», 3725 → «1:02:05» */
    public static string Format(int seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }
}
