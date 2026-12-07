using System.Globalization;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Cli;

/* Вывод командной строки для человека: коротко, по-русски, ширина — под обычный терминал */
static partial class Format
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static string LongDay(DateOnly d) => d.ToString("d MMMM yyyy", Ru);
    static string When(DateTime d) => d.ToString("d MMMM yyyy, HH:mm", Ru);
    static string Num(int n) => n.ToString("N0", Ru);

    public static void Info(TextWriter o, Chat chat)
    {
        o.WriteLine($"{chat.Name} — {chat.KindTitle.ToLower(Ru)}");
        if (chat.First is { } f && chat.Last is { } l) o.WriteLine($"  период       {When(f)} — {When(l)}");
        o.WriteLine($"  сообщений    {Num(chat.Messages.Count(m => !m.IsService))} (+ служебных {Num(chat.Messages.Count(m => m.IsService))}), дней с сообщениями {Num(chat.Index.Days.Count)}");
        o.WriteLine($"  участников   {chat.Participants.Count}" + (chat.Participants.Count > 0 ? $": {string.Join(", ", chat.Participants.Take(5).Select(p => p.Name))}{(chat.Participants.Count > 5 ? "…" : "")}" : ""));
        var media = Enum.GetValues<MediaSection>().Select(s => (s, n: s == MediaSection.Links ? chat.Index.Links.Count : chat.Index.Media(s).Count)).Where(x => x.n > 0);
        o.WriteLine($"  медиа        {string.Join(", ", media.Select(x => $"{ChatIndex.Title(x.s).ToLower(Ru)} {Num(x.n)}"))}");
        var missing = chat.Messages.OfType<MediaMessage>().Count(m => m.File.IsMissing);
        if (missing > 0) o.WriteLine($"  не выгружено {Num(missing)} {Plural(missing, "файл", "файла", "файлов")} (ограничение при экспорте)");
        if (chat.IsMerged) o.WriteLine($"  экспортов    {chat.Sources.Count} (склеены; подробнее — teletome sources)");
        else o.WriteLine($"  папка        {chat.Sources[0].Location}");
    }

    static string Span(DateTime? a, DateTime? b) => a is { } x && b is { } y ? $"{When(x)} — {When(y)}" : "пусто";

    static string Gap(TimeSpan t) => t.TotalDays >= 1 ? $"{(int)t.TotalDays} д {t.Hours} ч" : $"{(int)t.TotalHours} ч {t.Minutes} мин";

    /* Источники чата: сроки, перекрытия, пропуски и что сделала склейка */
    public static void Sources(TextWriter o, Chat chat)
    {
        o.WriteLine($"{chat.Name} — {chat.Sources.Count} {Plural(chat.Sources.Count, "экспорт", "экспорта", "экспортов")}");
        for (var i = 0; i < chat.Sources.Count; i++)
        {
            var s = chat.Sources[i];
            o.WriteLine($"  {i + 1}. {s.DisplayName}");
            o.WriteLine($"     {s.Location}");
            o.WriteLine($"     {Span(s.First, s.Last)} · сообщений {Num(s.MessageCount)}" + (s.MissingFiles > 0 ? $" · файлов не выгружено {Num(s.MissingFiles)}" : ""));
        }
        var m = chat.Merge;
        o.WriteLine();
        if (chat.IsMerged)
        {
            o.WriteLine($"Всего в файлах {Num(m.TotalMessages)}, в чате {Num(chat.Messages.Count)}: повторов убрано {Num(m.Duplicates)}, " +
                        $"правленых заменено поздней версией {Num(m.EditedReplaced)}, медиа дополнено из другого экспорта {Num(m.MediaFilled)}");
            o.WriteLine(m.Overlaps.Count == 0 ? "Перекрытий нет" : "Перекрытия");
            foreach (var x in m.Overlaps) o.WriteLine($"  {x.SourceA + 1} и {x.SourceB + 1}: {Span(x.From, x.To)}");
            o.WriteLine(m.Gaps.Count == 0 ? "Пропусков нет" : "Пропуски — этих периодов нет ни в одном экспорте");
            foreach (var g in m.Gaps) o.WriteLine($"  {Span(g.From, g.To)} ({Gap(g.Length)})");
        }
        else o.WriteLine("Экспорт один — склеивать нечего (ещё экспорт того же чата — опция --add).");
    }

    public static object SourcesJson(Chat chat) => new
    {
        name = chat.Name,
        messages = chat.Messages.Count,
        sources = chat.Sources.Select((s, i) => new { index = i, name = s.DisplayName, location = s.Location, first = s.First, last = s.Last, messages = s.MessageCount, missingFiles = s.MissingFiles }),
        merge = new
        {
            totalMessages = chat.Merge.TotalMessages,
            duplicates = chat.Merge.Duplicates,
            editedReplaced = chat.Merge.EditedReplaced,
            mediaFilled = chat.Merge.MediaFilled,
            overlaps = chat.Merge.Overlaps.Select(x => new { sourceA = x.SourceA, sourceB = x.SourceB, from = x.From, to = x.To }),
            gaps = chat.Merge.Gaps.Select(g => new { from = g.From, to = g.To, hours = Math.Round(g.Length.TotalHours, 1), beforeId = chat.Messages[g.BeforeIndex].Id, afterId = chat.Messages[g.AfterIndex].Id }),
        },
        seams = chat.Index.Seams.Select(x => new { index = x.Index, id = chat.Messages[x.Index].Id, from = x.FromSource, to = x.ToSource }),
    };

    public static object InfoJson(Chat chat) => new
    {
        name = chat.Name,
        kind = chat.Kind.ToString(),
        first = chat.First,
        last = chat.Last,
        messages = chat.Messages.Count(m => !m.IsService),
        service = chat.Messages.Count(m => m.IsService),
        days = chat.Index.Days.Count,
        participants = chat.Participants.Count,
        media = Enum.GetValues<MediaSection>().ToDictionary(s => s.ToString().ToLowerInvariant(), s => s == MediaSection.Links ? chat.Index.Links.Count : chat.Index.Media(s).Count),
        missingFiles = chat.Messages.OfType<MediaMessage>().Count(m => m.File.IsMissing),
        location = chat.Sources[0].Location,
        sources = chat.Sources.Count,
    };

    public static void Hits(TextWriter o, int total, IReadOnlyList<SearchHit> hits)
    {
        if (total == 0) { o.WriteLine("Ничего не найдено."); return; }
        o.WriteLine(total == hits.Count ? $"Найдено: {Num(total)}" : $"Найдено: {Num(total)}, показаны первые {hits.Count} (все — --limit 0)");
        foreach (var h in hits)
        {
            o.WriteLine();
            o.WriteLine($"№{h.Message.Id} · {When(h.Message.Date)} · {h.Message.Author?.Name ?? "—"}");
            o.WriteLine("  " + Snippet(h));
        }
    }

    /* Как выделить совпадение: в терминале — инверсией цвета, в файле или канале — ⟦…⟧ (кавычки «» бывают в самом тексте) */
    public static (string Open, string Close) Highlight { get; set; } = ("⟦", "⟧");

    /* Кусок текста вокруг первого совпадения */
    static string Snippet(SearchHit h)
    {
        var text = ChatSearch.Searchable(h.Message).Replace('\n', ' ').Replace('\uE000', '\uFFFD').Replace('\uE001', '\uFFFD');
        if (h.Ranges.Count == 0) return Cut(h.Message.Preview.Replace('\n', ' '), 110);
        var (start, len) = h.Ranges[0];
        var from = Math.Max(0, start - 40);
        var to = Math.Min(text.Length, start + len + 60);
        var (open, close) = Highlight;
        return (from > 0 ? "…" : "") + text[from..start] + open + text.Substring(start, len) + close + text[(start + len)..to] + (to < text.Length ? "…" : "");
    }

    public static void Day(TextWriter o, DateOnly day, IReadOnlyList<Message> list)
    {
        o.WriteLine($"{LongDay(day)} — {list.Count} {Plural(list.Count, "сообщение", "сообщения", "сообщений")}");
        foreach (var m in list) Line(o, m);
    }

    public static void Show(TextWriter o, Chat chat, Message m, IReadOnlyList<Message> around)
    {
        if (around.Count > 1)
        {
            foreach (var x in around) Line(o, x, x == m ? "▶" : " ");
            o.WriteLine();
        }
        o.WriteLine($"№{m.Id} · {When(m.Date)}{(m.Edited is { } ed ? $" · изменено {When(ed)}" : "")}");
        o.WriteLine($"Автор: {m.Author?.Name ?? "—"}{(m.Signature is null ? "" : $" (подпись: {m.Signature})")}");
        if (m.ForwardedFrom is not null) o.WriteLine($"Переслано от: {m.ForwardedFrom}");
        if (m.ViaBot is not null) o.WriteLine($"Через бота: {m.ViaBot}");
        if (m.ReplyToId is { } r) o.WriteLine(m.ReplyTo is { } t ? $"Ответ на №{r}: {Cut(t.Preview.Replace('\n', ' '), 80)}" : $"Ответ на №{r} (его нет в экспорте)");
        switch (m)
        {
            case MediaMessage x:
                o.WriteLine($"{x.KindTitle}: " + (x.File.Path ?? $"не выгружен — {x.File.MissingReason}") + (x.File.Size is { } size ? $" ({Size(size)})" : ""));
                if (x.DurationSeconds is { } d) o.WriteLine($"Длительность: {Duration.Format(d)}");
                break;
            case PollMessage p:
                o.WriteLine($"Опрос{(p.Poll.Closed ? " (завершён)" : "")}: {p.Poll.Question} — голосов {p.Poll.TotalVoters}");
                foreach (var a in p.Poll.Answers) o.WriteLine($"  {(a.Chosen ? "✓" : " ")} {Cut(a.Text, 40),-40} {a.Voters,5}  {p.Poll.Share(a):P0}");
                break;
            case LocationMessage l:
                o.WriteLine($"Место: {l.Preview} — {l.MapUrl}");
                break;
            case ContactMessage c:
                o.WriteLine($"Контакт: {c.FullName} {c.Phone}");
                break;
            case ServiceMessage s:
                o.WriteLine(s.Description);
                break;
        }
        if (!m.Text.IsEmpty) { o.WriteLine(); o.WriteLine(m.Text.Plain); }
        var links = m.Text.Links.Select(l => l.Target!).Concat(m.Buttons.SelectMany(b => b).Where(b => b.Url is not null).Select(b => b.Url!)).Distinct().ToList();
        if (links.Count > 0) { o.WriteLine(); o.WriteLine("Ссылки:"); foreach (var l in links) o.WriteLine("  " + l); }
        if (m.Reactions.Count > 0) { o.WriteLine(); o.WriteLine("Реакции: " + string.Join("  ", m.Reactions.Select(x => $"{(x.IsCustom ? "★" : x.Emoji)} {x.Count}"))); }
    }

    public static void Media(TextWriter o, Chat chat, MediaSection s)
    {
        if (s == MediaSection.Links)
        {
            o.WriteLine($"Ссылки — {Num(chat.Index.Links.Count)}");
            foreach (var l in chat.Index.Links) o.WriteLine($"  №{l.Message.Id,-6} {l.Message.Date:dd.MM.yyyy}  {l.Url}");
            return;
        }
        var list = chat.Index.Media(s);
        o.WriteLine($"{ChatIndex.Title(s)} — {Num(list.Count)}");
        foreach (var m in list)
        {
            var file = m is MediaMessage x ? (x.File.Path ?? "(не выгружен)") + (x.File.Size is { } size ? $"  {Size(size)}" : "") : "";
            o.WriteLine($"  №{m.Id,-6} {m.Date:dd.MM.yyyy}  {Cut(m.Preview.Replace('\n', ' '), 50),-50}  {file}");
        }
    }

    public static void Members(TextWriter o, Chat chat)
    {
        o.WriteLine($"Участники — {chat.Participants.Count}");
        foreach (var p in chat.Participants)
            o.WriteLine($"  {Cut(p.Name, 28),-28} {Num(p.MessageCount),8}  {p.First:dd.MM.yyyy} — {p.Last:dd.MM.yyyy}  {p.Id}");
    }

    static void Line(TextWriter o, Message m, string mark = " ")
    {
        var who = m.IsService ? "·" : Cut(m.Author?.Name ?? "—", 17);
        o.WriteLine($"{mark} {m.Date:HH:mm} №{m.Id,-6} {who,-18} {Cut(m.Preview.Replace('\n', ' '), 90)}");
    }

    public static object MessageJson(Message m, IReadOnlyList<(int Start, int Length)>? ranges = null) => new
    {
        id = m.Id,
        date = m.Date,
        author = m.Author?.Name,
        authorId = m.Author?.Id,
        kind = m.Kind.ToString().ToLowerInvariant(),
        text = m.Text.IsEmpty ? null : m.Text.Plain,
        preview = m.Preview,
        replyTo = m.ReplyToId,
        file = (m as MediaMessage)?.File.Path,
        missing = (m as MediaMessage)?.File.MissingReason,
        matches = ranges is { Count: > 0 } ? ranges.Select(r => new { start = r.Start, length = r.Length }) : null,
    };

    static string Title(MessageKind k) => k switch
    {
        MessageKind.Text => "Текст",
        MessageKind.Service => "Служебные",
        _ => KindTitle(k),
    };

    static string KindTitle(MessageKind k) => k switch
    {
        MessageKind.Photo => "Фото",
        MessageKind.Video => "Видео",
        MessageKind.VideoNote => "Видеосообщения",
        MessageKind.Voice => "Голосовые",
        MessageKind.Audio => "Аудио",
        MessageKind.File => "Файлы",
        MessageKind.Sticker => "Стикеры",
        MessageKind.Animation => "GIF",
        MessageKind.Poll => "Опросы",
        MessageKind.Contact => "Контакты",
        MessageKind.Location => "Места",
        MessageKind.Game => "Игры",
        MessageKind.Invoice => "Счета",
        MessageKind.Giveaway => "Розыгрыши",
        _ => k.ToString(),
    };

    static string Bar(int n, int max) => new('█', max == 0 ? 0 : (int)Math.Round(20.0 * n / max));
    static string Cut(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";

    public static string Size(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} Б",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} КБ",
        < 1024L * 1024 * 1024 => $"{bytes / 1024.0 / 1024:0.#} МБ",
        _ => $"{bytes / 1024.0 / 1024 / 1024:0.##} ГБ",
    };

    static string Plural(int n, string one, string few, string many)
    {
        var a = Math.Abs(n) % 100;
        if (a is >= 11 and <= 14) return many;
        return (a % 10) switch { 1 => one, >= 2 and <= 4 => few, _ => many };
    }
}
