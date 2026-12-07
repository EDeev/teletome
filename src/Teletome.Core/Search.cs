using System.Text.RegularExpressions;
using Teletome.Core.Model;

namespace Teletome.Core;

/* Условия поиска. Пустой текст — подходят все сообщения, прошедшие остальные условия (так работают фильтры «только
   участник», «только фото за март») */
public sealed record SearchQuery
{
    public string Text { get; init; } = "";
    public bool Regex { get; init; }
    public bool MatchCase { get; init; }

    /* «е» и «ё» не различаются (по умолчанию да, как в поиске Telegram); не зависит от регистра */
    public bool FoldYo { get; init; } = true;

    /* Другие формы слова: «отчёт» находит «отчёта», «отчёты». Для одного слова без регулярного выражения: у слова от
       пяти букв отрезается окончание, ищется основа в начале слова, подсвечивается слово целиком */
    public bool WordForms { get; init; }

    /* Автор — идентификатор участника (Participant.Id) */
    public string? AuthorId { get; init; }

    /* Период: Since — включительно, Until — включительно (это дни, а не моменты) */
    public DateOnly? Since { get; init; }
    public DateOnly? Until { get; init; }

    /* Виды сообщений; пусто — любые */
    public IReadOnlySet<MessageKind> Kinds { get; init; } = new HashSet<MessageKind>();

    /* Только сообщения со ссылками */
    public bool WithLinks { get; init; }

    public bool IsEmpty => Text.Length == 0 && AuthorId is null && Since is null && Until is null && Kinds.Count == 0 && !WithLinks;
}

/* Совпадение: сообщение и места в его тексте (для подсветки) */
public sealed record SearchHit(Message Message, IReadOnlyList<(int Start, int Length)> Ranges);

/* Неверное регулярное выражение — понятная причина для окна и командной строки */
public sealed class SearchException(string message, Exception? inner = null) : Exception(message, inner);

/* Поиск по чату. События — ход поиска (для полосы в окне) и итог */
public sealed class ChatSearch
{
    public event EventHandler<double>? ProgressChanged;
    public event EventHandler<IReadOnlyList<SearchHit>>? Completed;

    public static IReadOnlyList<SearchHit> Run(Chat chat, SearchQuery query, CancellationToken ct = default) =>
        new ChatSearch().Find(chat, query, ct);

    public IReadOnlyList<SearchHit> Find(Chat chat, SearchQuery query, CancellationToken ct = default)
    {
        var matcher = Matcher(query);
        var hits = new List<SearchHit>();
        var all = chat.Messages;
        for (var i = 0; i < all.Count; i++)
        {
            if ((i & 1023) == 0)
            {
                ct.ThrowIfCancellationRequested();
                ProgressChanged?.Invoke(this, (double)i / Math.Max(1, all.Count));
            }
            var m = all[i];
            if (!Passes(m, query)) continue;
            if (matcher is null) { hits.Add(new SearchHit(m, [])); continue; }
            var ranges = matcher(Searchable(m));
            if (ranges.Count > 0) hits.Add(new SearchHit(m, ranges));
        }
        ProgressChanged?.Invoke(this, 1);
        Completed?.Invoke(this, hits);
        return hits;
    }

    public Task<IReadOnlyList<SearchHit>> FindAsync(Chat chat, SearchQuery query, CancellationToken ct = default) =>
        Task.Run(() => Find(chat, query, ct), ct);

    /* Текст, по которому ищем: сам текст, а у медиа и опросов — ещё имя файла, вопрос и варианты. Подсветка — только в
       пределах текста сообщения (позиции дальше Text.Plain интерфейс не подсвечивает) */
    public static string Searchable(Message m) => m switch
    {
        MediaMessage { FileName: { } f } x => x.Text.Plain + "\n" + f + (x.Title is null ? "" : "\n" + x.Performer + " " + x.Title),
        PollMessage p => p.Text.Plain + "\n" + p.Poll.Question + "\n" + string.Join("\n", p.Poll.Answers.Select(a => a.Text)),
        ContactMessage c => c.FullName + " " + c.Phone,
        LocationMessage l => $"{l.PlaceName} {l.Address}",
        ServiceMessage s => s.Description,
        _ => m.Text.Plain,
    };

    static bool Passes(Message m, SearchQuery q)
    {
        // «Сообщения участника» — его сообщения; служебные (вступил, закрепил) сюда не входят, как в поиске Telegram
        if (q.AuthorId is not null && (m.IsService || m.Author?.Id != q.AuthorId)) return false;
        if (q.Since is { } since && m.Day < since) return false;
        if (q.Until is { } until && m.Day > until) return false;
        if (q.Kinds.Count > 0 && !q.Kinds.Contains(m.Kind)) return false;
        if (q.WithLinks && !m.Text.Links.Any() && !m.Buttons.SelectMany(r => r).Any(b => b.Url is not null)) return false;
        return true;
    }

    static Func<string, IReadOnlyList<(int, int)>>? Matcher(SearchQuery q)
    {
        if (q.Text.Length == 0) return null;
        if (q.Regex)
        {
            Regex re;
            try
            {
                re = new Regex(q.Text, (q.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant,
                    TimeSpan.FromMilliseconds(200));
            }
            catch (ArgumentException e) { throw new SearchException($"Неверное регулярное выражение: {e.Message}", e); }
            return s =>
            {
                try { return re.Matches(s).Where(x => x.Length > 0).Select(x => (x.Index, x.Length)).ToList(); }
                catch (RegexMatchTimeoutException e)
                {
                    // Пропустить сообщение молча — значит выдать неполный результат за полный
                    throw new SearchException("Регулярное выражение слишком сложное: проверка одного сообщения заняла больше 0,2 с. Упростите выражение", e);
                }
            };
        }
        // «ё» и «е» сводятся к одной букве заменой той же длины: позиции подсветки остаются верными
        var cmp = q.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var fold = (string x) => q.FoldYo ? x.Replace('ё', 'е').Replace('Ё', 'Е') : x;
        var needle = fold(q.Text);
        if (q.WordForms && Stem(needle) is { } stem)
            return text =>
            {
                var s = fold(text);
                var list = new List<(int, int)>();
                for (var at = s.IndexOf(stem, cmp); at >= 0; at = s.IndexOf(stem, at + 1, cmp))
                {
                    if (at > 0 && char.IsLetter(s[at - 1])) continue;   // основа — только в начале слова
                    var end = at + stem.Length;
                    while (end < s.Length && char.IsLetter(s[end])) end++;
                    list.Add((at, end - at));
                    at = end - 1;
                }
                return list;
            };
        return text =>
        {
            var s = fold(text);
            var list = new List<(int, int)>();
            for (var at = s.IndexOf(needle, cmp); at >= 0; at = s.IndexOf(needle, at + needle.Length, cmp)) list.Add((at, needle.Length));
            return list;
        };
    }

    /* Окончания русских слов, длинные раньше коротких */
    static readonly string[] Endings =
    [
        "иями", "ями", "ами", "ого", "его", "ому", "ему", "ыми", "ими", "иях", "ах", "ях", "ам", "ям", "ом", "ем", "ой", "ей", "ий", "ый",
        "ая", "яя", "ое", "ее", "ые", "ие", "ов", "ев", "ую", "юю", "а", "я", "ы", "и", "у", "ю", "е", "о", "ь", "й",
    ];

    /* Основа одного слова для поиска по формам; null — слово короткое, их несколько или это не слово целиком из букв */
    public static string? Stem(string word)
    {
        word = word.Trim();
        if (word.Length < 5 || !word.All(char.IsLetter)) return null;
        var low = word.ToLowerInvariant();
        foreach (var e in Endings)
            if (low.EndsWith(e, StringComparison.Ordinal) && word.Length - e.Length >= 4) return word[..^e.Length];
        return word;
    }
}
