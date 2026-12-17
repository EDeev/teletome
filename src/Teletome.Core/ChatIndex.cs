using Teletome.Core.Model;

namespace Teletome.Core;

/* Разделы «Общих медиа» — как в Telegram */
public enum MediaSection
{
    Photos,
    Videos,
    Files,
    Voice,
    Audio,
    Links,
    Polls,
}

/* Ссылка из текста сообщения */
public sealed record LinkEntry(Message Message, string Url, string Text);

/* Указатели по чату: дни, месяцы, медиа, ссылки. Строятся один раз при открытии — переходы и вкладки потом мгновенные */
public sealed class ChatIndex
{
    readonly Chat chat;
    readonly Dictionary<int, Message> byId = new();
    readonly SortedDictionary<DateOnly, int> firstOfDay = new();
    readonly Dictionary<MediaSection, List<Message>> media = new();
    readonly List<LinkEntry> links = [];
    readonly List<Seam> seams = [];
    readonly Dictionary<int, Seam> seamAt = new();
    readonly Dictionary<int, ChatGap> gapAfter = new();

    internal ChatIndex(Chat chat)
    {
        this.chat = chat;
        foreach (var s in Enum.GetValues<MediaSection>()) media[s] = [];
        foreach (var m in chat.Messages)
        {
            byId.TryAdd(m.Id, m);
            firstOfDay.TryAdd(m.Day, m.Index);
            if (Section(m) is { } section) media[section].Add(m);
            foreach (var l in m.Text.Links) links.Add(new LinkEntry(m, l.Target!, l.Text));
            if (m.Text.Links.Any()) media[MediaSection.Links].Add(m);
            foreach (var b in m.Buttons.SelectMany(r => r).Where(b => b.Url is not null)) links.Add(new LinkEntry(m, b.Url!, b.Text));
        }
        for (var i = 1; i < chat.Messages.Count; i++)
            if (chat.Messages[i].SourceIndex != chat.Messages[i - 1].SourceIndex)
                seams.Add(new Seam(i, chat.Messages[i - 1].SourceIndex, chat.Messages[i].SourceIndex));
        foreach (var s in seams) seamAt[s.Index] = s;
        foreach (var g in chat.Merge.Gaps) gapAfter[g.BeforeIndex] = g;
        Days = firstOfDay.Keys.ToList();
        ActiveDays = chat.Messages.Where(m => !m.IsService).Select(m => m.Day).Distinct().Count();
        Months = Days.Select(d => new DateOnly(d.Year, d.Month, 1)).Distinct().ToList();
    }

    /* Дней с сообщениями. Дни, где были только служебные записи, не в счёт - как и в статистике */
    public int ActiveDays { get; }

    /* Дни, в которые есть сообщения (по возрастанию) — для календаря */
    public IReadOnlyList<DateOnly> Days { get; }

    /* Месяцы с сообщениями (первое число месяца) — для шкалы */
    public IReadOnlyList<DateOnly> Months { get; }

    public IReadOnlyList<LinkEntry> Links => links;

    /* Стыки склеенных экспортов: места в ленте, где сообщение взято из другого экспорта, чем предыдущее (у одного
       экспорта — пусто). В зоне перекрытия стыков может быть несколько: там версии правленных сообщений берутся из
       разных экспортов */
    public IReadOnlyList<Seam> Seams => seams;

    /* Пропуски между покрытиями экспортов — для плашки «здесь нет сообщений» в ленте */
    public IReadOnlyList<ChatGap> Gaps => chat.Merge.Gaps;

    /* Стык перед сообщением с этим номером в ленте или null */
    public Seam? SeamAt(int index) => seamAt.GetValueOrDefault(index);

    /* Пропуск сразу после сообщения с этим номером в ленте или null */
    public ChatGap? GapAfter(int index) => gapAfter.GetValueOrDefault(index);

    public Message? ById(int id) => byId.GetValueOrDefault(id);

    public IReadOnlyList<Message> Media(MediaSection section) => media[section];

    public int MessagesOn(DateOnly day)
    {
        if (!firstOfDay.TryGetValue(day, out var start)) return 0;
        var n = 0;
        for (var i = start; i < chat.Messages.Count && chat.Messages[i].Day == day; i++) n++;
        return n;
    }

    /* Первое сообщение в этот день или, если в этот день ничего нет, — ближайшее после него (последнее сообщение чата,
       если дата позже конца); для чата без сообщений — null */
    public Message? FirstOnOrAfter(DateOnly day)
    {
        if (chat.Messages.Count == 0) return null;
        if (firstOfDay.TryGetValue(day, out var i)) return chat.Messages[i];
        var next = Days.FirstOrDefault(d => d > day);
        return next == default ? chat.Messages[^1] : chat.Messages[firstOfDay[next]];
    }

    public Message? FirstInMonth(int year, int month) => FirstOnOrAfter(new DateOnly(year, month, 1));

    /* В какой раздел «Общих медиа» попадает сообщение (ссылки — отдельно: у сообщения с фото тоже бывают ссылки) */
    public static MediaSection? Section(Message m) => m.Kind switch
    {
        MessageKind.Photo => MediaSection.Photos,
        MessageKind.Video or MessageKind.Animation or MessageKind.VideoNote => MediaSection.Videos,
        MessageKind.File => MediaSection.Files,
        MessageKind.Voice => MediaSection.Voice,
        MessageKind.Audio => MediaSection.Audio,
        MessageKind.Poll => MediaSection.Polls,
        _ => null,
    };

    public static string Title(MediaSection s) => s switch
    {
        MediaSection.Photos => "Фото",
        MediaSection.Videos => "Видео",
        MediaSection.Files => "Файлы",
        MediaSection.Voice => "Голосовые",
        MediaSection.Audio => "Аудио",
        MediaSection.Links => "Ссылки",
        _ => "Опросы",
    };
}
