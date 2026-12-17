using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.ViewModels;

/* Экран статистики (макет, раздел 5): всё считает библиотека (ChatStats), здесь — только подготовка к показу. Период и
   участник — вверху; у канала другой набор разделов (по годам, часы публикаций, сайты, рубрики) */
public sealed partial class StatsViewModel : ViewModelBase
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly ChatViewModel chat;
    CancellationTokenSource? cts;

    public StatsViewModel(ChatViewModel chat)
    {
        this.chat = chat;
        People = [new PersonPick(null, "Все участники"), .. chat.Chat.Participants.Select(p => new PersonPick(p, p.Name))];
        Person = People[0];
        _ = RecomputeAsync();
    }

    public bool IsChannel => chat.Chat.IsChannel;
    public bool IsGroup => !chat.Chat.IsChannel;
    public IReadOnlyList<PersonPick> People { get; }

    /* Период ключом (макет, решение 29): "all" — весь чат, "30" — последние 30 дней, "yyyy-MM" — месяц */
    [ObservableProperty] public partial string PeriodKey { get; set; } = "all";
    [ObservableProperty] public partial PersonPick Person { get; set; }
    [ObservableProperty] public partial ChatStats? Stats { get; set; }
    [ObservableProperty] public partial bool IsBusy { get; set; }

    /* Сравнение с прошлым периодом (тот же отрезок перед выбранным); для всего чата недоступно */
    [ObservableProperty] public partial bool Compare { get; set; }
    [ObservableProperty] public partial ChatStats? Previous { get; set; }

    /* Карточка фильтров раскрыта (плавающая кнопка в правом верхнем углу) */
    [ObservableProperty] public partial bool IsFilterOpen { get; set; }

    partial void OnPeriodKeyChanged(string value)
    {
        if (value == "all") Compare = false;
        _ = RecomputeAsync();
    }

    partial void OnCompareChanged(bool value) => _ = RecomputeAsync();

    static readonly string[] MonthsShort = ["янв", "фев", "мар", "апр", "май", "июн", "июл", "авг", "сен", "окт", "ноя", "дек"];
    static readonly string[] MonthsWith = ["январём", "февралём", "мартом", "апрелем", "маем", "июнем", "июлем", "августом", "сентябрём", "октябрём", "ноябрём", "декабрём"];

    DateOnly LastDay => chat.Chat.Last is { } l ? DateOnly.FromDateTime(l) : DateOnly.FromDateTime(DateTime.Today);

    /* Выбранный период и тот, с которым сравниваем; null — весь чат или прошлого периода нет в выгрузке */
    (DateOnly From, DateOnly To)? Range(string key)
    {
        if (key == "30") return (LastDay.AddDays(-29), LastDay);
        if (key.Length == 7 && DateOnly.TryParseExact(key + "-01", "yyyy-MM-dd", out var m)) return (m, m.AddMonths(1).AddDays(-1));
        return null;
    }

    (DateOnly From, DateOnly To)? PreviousRange
    {
        get
        {
            if (Range(PeriodKey) is not { } r) return null;
            var prev = PeriodKey == "30" ? (r.From.AddDays(-30), r.From.AddDays(-1)) : (r.From.AddMonths(-1), r.From.AddDays(-1));
            return chat.Chat.First is { } f && prev.Item2 < DateOnly.FromDateTime(f) ? null : prev;
        }
    }

    public bool CanCompare => PreviousRange is not null;
    string CompareWith => PeriodKey == "30" ? "прошлыми 30 днями" : PreviousRange is { } p ? MonthsWith[p.From.Month - 1] : "";
    public string CompareTitle => CanCompare ? "Сравнить с " + CompareWith : "Сравнить с прошлым периодом";
    public string CompareNote => CanCompare ? "рядом будут цифры прошлого периода" : "выберите месяц или 30 дней";
    public bool HasCompare => Compare && Previous is not null;

    public string AllTitle => IsChannel ? "Весь канал" : "Весь чат";
    public bool IsAll => PeriodKey == "all";
    public bool Is30 => PeriodKey == "30";

    /* Месяцы кнопками по годам: свежий год сверху, месяцы по порядку */
    public IReadOnlyList<MonthYear> Years => chat.Chat.Index.Months.GroupBy(m => m.Year).OrderByDescending(g => g.Key)
        .Select(g => new MonthYear(g.Key.ToString(Ru), g.OrderBy(m => m).Select(m => new MonthChip($"{m:yyyy-MM}", MonthsShort[m.Month - 1], $"{m:yyyy-MM}" == PeriodKey)).ToList())).ToList();

    public IReadOnlyList<PersonChip> PersonChips => People.Skip(1).Select(p => new PersonChip(p, new Avatar(p.Who!.Initials, p.Who.ColorIndex), p.Who.Name.Split(' ')[0], Person == p)).ToList();
    public bool IsEveryone => Person?.Who is null;

    /* Сколько фильтров включено — число на плавающей кнопке */
    public int ActiveFilters => (PeriodKey != "all" ? 1 : 0) + (Person?.Who is null ? 0 : 1) + (HasCompare ? 1 : 0);
    public bool HasActiveFilters => ActiveFilters > 0;

    /* Строка над карточками: крупно период, под ним участник и сравнение */
    public string HeroTitle => PeriodKey switch
    {
        "all" => chat.Chat.First is { } f && chat.Chat.Last is { } l ? $"{f.ToString(f.Year == l.Year ? "d MMMM" : "d MMMM yyyy", Ru)} — {l.ToString("d MMMM yyyy", Ru)}" : AllTitle,
        "30" => "Последние 30 дней",
        _ => Range(PeriodKey) is { } r ? MonthTitle(r.From) : AllTitle,
    };
    public string HeroSub => string.Join(" · ", new[] { IsChannel ? (IsAll ? "весь канал" : "") : Person?.Who?.Name ?? "все участники", HasCompare ? "сравнение с " + CompareWith : "" }.Where(x => x.Length > 0));
    /* «Ноябрь 2026»: название месяца в именительном падеже с заглавной */
    static string MonthTitle(DateOnly d) { var m = Ru.DateTimeFormat.GetMonthName(d.Month); return char.ToUpper(m[0], Ru) + m[1..] + " " + d.Year; }

    public string Title => Person?.Who is { } w ? "Статистика: " + w.Name : "Статистика";

    [RelayCommand] void ToggleFilter() => IsFilterOpen = !IsFilterOpen;
    [RelayCommand] void SetPeriod(string? key) => PeriodKey = key ?? "all";
    [RelayCommand] void SetPerson(PersonPick? p) => Person = p ?? People[0];
    [RelayCommand] void ResetFilters() { Compare = false; Person = People[0]; PeriodKey = "all"; }

    partial void OnPersonChanged(PersonPick value)
    {
        if (value is null) { Person = People[0]; return; }
        _ = RecomputeAsync();
    }

    async Task RecomputeAsync()
    {
        cts?.Cancel();
        var my = cts = new CancellationTokenSource();
        IsBusy = true;
        var r = Range(PeriodKey);
        var q = new StatsQuery { ParticipantId = Person?.Who?.Id, Since = r?.From, Until = r?.To };
        var prev = Compare ? PreviousRange : null;
        var (s, p) = await Task.Run(() => (ChatStats.Of(chat.Chat, q),
            prev is { } pr ? ChatStats.Of(chat.Chat, q with { Since = pr.From, Until = pr.To }) : null));
        if (my.IsCancellationRequested) return;
        Previous = p;
        Stats = s;
        IsBusy = false;
        foreach (var name in Computed) OnPropertyChanged(name);
    }

    static readonly string[] Computed = typeof(StatsViewModel).GetProperties()
        .Where(p => p.GetMethod is { IsStatic: false } && p.SetMethod is null && p.Name is not (nameof(People) or nameof(ReplyBucketTitles) or nameof(LengthTitles) or nameof(FileStem)))
        .Select(p => p.Name).ToArray();

    ChatStats S => Stats!;
    bool Ready => Stats is not null;
    static string N(int n) => n.ToString("N0", Ru);
    static string D(DateOnly d) => d.ToString(d.Year == DateTime.Now.Year ? "d MMMM" : "d MMMM yyyy", Ru);
    /* Чат шёл несколько лет: у дат пишется год, иначе "566 дней подряд: 16 дек. - 3 июл." не понять */
    bool ManyYears => chat.Chat.First?.Year != chat.Chat.Last?.Year;
    string Days(DateTime a, DateTime b) => Dates.Range(a, b, shortMonth: true, lastYear: ManyYears);

    static string Span(TimeSpan t) => t.TotalMinutes < 60 ? $"{t.TotalMinutes:0} мин" : t.TotalHours < 48 ? $"{t.TotalHours:0.#} ч".Replace('.', ',') : $"{(int)t.TotalDays} д {t.Hours} ч";

    /* Под заголовком — только название чата: период теперь в строке над карточками */
    public string Subtitle => chat.Chat.Name;

    /* Изменение к прошлому периоду: «▼ 21 % · было 29» */
    string? Delta(double now, double? was)
    {
        if (!HasCompare || was is not { } b || b == 0) return null;
        var d = (int)Math.Round((now - b) / b * 100);
        return $"{(d > 0 ? "▲" : d < 0 ? "▼" : "=")} {Math.Abs(d)} % · было {N((int)Math.Round(b))}";
    }

    /* Таблица «Сравнение периодов»: этот, прошлый, изменение */
    public IReadOnlyList<CompareRow> CompareRows
    {
        get
        {
            if (!Ready || !HasCompare || Previous is not { } P) return [];
            CompareRow Row(string t, double a, double b, Func<double, string>? f = null)
            {
                f ??= x => N((int)Math.Round(x));
                var d = b == 0 ? "—" : $"{((a - b) > 0 ? "▲ " : (a - b) < 0 ? "▼ " : "")}{Math.Abs((int)Math.Round((a - b) / b * 100))} %";
                return new CompareRow(t, f(a), f(b), d);
            }
            var avg = (Func<double, string>)(x => x.ToString("0.0", Ru));
            var rows = new List<CompareRow> { Row(IsChannel ? "Постов" : "Сообщений", S.Total, P.Total), Row("Дней с сообщениями", S.ActiveDays, P.ActiveDays), Row("В среднем в день", S.AveragePerDay, P.AveragePerDay, avg) };
            if (!IsChannel && Person?.Who is null) rows.Add(Row("Писали участников", S.Participants.Count(x => x.Count > 0), P.Participants.Count(x => x.Count > 0)));
            rows.Add(Row("Реакций", S.ReactionsTotal, P.ReactionsTotal));
            return rows;
        }
    }

    public string CompareSub => HasCompare && Range(PeriodKey) is { } a && PreviousRange is { } b ? $"{D(a.From)} — {D(a.To)} и {D(b.From)} — {D(b.To)}" : "";

    // ---- сводка ----

    public IReadOnlyList<Kpi> Kpis
    {
        get
        {
            if (!Ready) return [];
            var list = new List<Kpi>
            {
                new(N(S.Total), IsChannel ? "постов" : "сообщений", S.ServiceCount > 0 ? $"+ {N(S.ServiceCount)} служебных" : $"с {S.First:d MMM yyyy}", Delta(S.Total, Previous?.Total)),
                new($"{N(S.ActiveDays)} / {N(S.PeriodDays)}", "дней с сообщениями", $"в среднем {S.AveragePerActiveDay:0.#} в день", Delta(S.ActiveDays, Previous?.ActiveDays)),
            };
            if (S.LongestStreak is { } st) list.Add(new($"{Plural.Of(st.Days, "день", "дня", "дней")}", "самая длинная серия", $"подряд: {Days(st.From.ToDateTime(default), st.To.ToDateTime(default))}"));
            if (S.LongestPauses.FirstOrDefault() is { } p) list.Add(new(Span(p.End - p.Start), "самая долгая тишина", Days(p.Start, p.End)));
            if (IsChannel) list.Add(new(N(S.ReactionsTotal), "реакций", S.ReactionsByEmoji.Take(2).Select(e => $"{e.Name} {N(e.Count)}").DefaultIfEmpty("").Aggregate((a, b) => a + " · " + b), Delta(S.ReactionsTotal, Previous?.ReactionsTotal)));
            else if (S.MedianReply is { } mr) list.Add(new(Span(mr), "медиана ответа", $"по {Plural.Of(S.RepliesToOthers, "ответу", "ответам", "ответам")}"));
            return list;
        }
    }

    // ---- графики ----

    public IReadOnlyList<int> WeekValues => Ready ? S.ByWeek.Select(w => w.Count).ToList() : [];
    public IReadOnlyList<string> WeekTips => Ready ? S.ByWeek.Select(w => $"неделя с {w.Week:d MMMM}: {Plural.Messages(w.Count)}").ToList() : [];
    public string WeekPeak => Ready && S.ByWeek.Count > 0 ? $"больше всего — неделя с {S.ByWeek.MaxBy(w => w.Count)!.Week:d MMMM}, {N(S.ByWeek.Max(w => w.Count))}" : "";
    public IReadOnlyList<string> WeekLabels => Ready ? Labels(S.ByWeek.Select(w => w.Week).ToList()) : [];

    static IReadOnlyList<string> Labels(IReadOnlyList<DateOnly> points)
    {
        if (points.Count == 0) return [];
        var months = points.Select(d => new DateOnly(d.Year, d.Month, 1)).Distinct().ToList();
        var step = Math.Max(1, months.Count / 6);
        return months.Where((_, i) => i % step == 0).Select(m => m.ToString(months.Count > 12 ? "MMM yy" : "MMMM", Ru)).ToList();
    }

    public IReadOnlyList<int> HeatValues => Ready ? S.Heat.SelectMany(r => r).ToList() : [];
    public IReadOnlyList<string> HeatTips
    {
        get
        {
            if (!Ready) return [];
            string[] days = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"];
            return S.Heat.SelectMany((r, d) => r.Select((v, h) => $"{days[d]}, {h}:00 — {v}")).ToList();
        }
    }

    public string HeatPeak
    {
        get
        {
            if (!Ready || HeatValues.Count == 0 || HeatValues.Max() == 0) return "";
            string[] days = ["понедельник", "вторник", "среда", "четверг", "пятница", "суббота", "воскресенье"];
            var i = HeatValues.ToList().IndexOf(HeatValues.Max());
            return $"чаще всего — {days[i / 24]} в {i % 24}:00";
        }
    }

    public IReadOnlyList<int> DayValues => Ready ? DayGrid().Values : [];
    public IReadOnlyList<string> DayTips => Ready ? DayGrid().Tips : [];
    public string DayPeak => Ready && S.TopDays.FirstOrDefault() is { } t
        ? $"рекорд — {D(t.Day)}, {Plural.Messages(t.Count)}; пустых дней — {N(S.PeriodDays - S.ActiveDays)}" + (S.ByDay.Count > 7 * 53 ? "; показаны последние 12 месяцев" : "") : "";

    /* Календарь по дням: столбцы — недели с понедельника, пустые клетки до начала периода */
    (IReadOnlyList<int> Values, IReadOnlyList<string> Tips) DayGrid()
    {
        if (S.ByDay.Count == 0) return ([], []);
        var lead = ((int)S.ByDay[0].Day.DayOfWeek + 6) % 7;
        var days = S.ByDay.TakeLast(7 * 53).ToList();   // не больше года — иначе клетки мельчают
        lead = ((int)days[0].Day.DayOfWeek + 6) % 7;
        var values = Enumerable.Repeat(0, lead).Concat(days.Select(d => d.Count)).ToList();
        var tips = Enumerable.Repeat("", lead).Concat(days.Select(d => $"{d.Day:d MMMM yyyy}: {Plural.Messages(d.Count)}")).ToList();
        return (values, tips);
    }

    public IReadOnlyList<int> YearValues => Ready ? S.ByYear.Select(y => y.Count).ToList() : [];
    public IReadOnlyList<string> YearLabels => Ready ? S.ByYear.Select(y => y.Year.ToString(CultureInfo.InvariantCulture)).ToList() : [];
    public IReadOnlyList<string> YearTips => Ready ? S.ByYear.Select(y => $"{y.Year}: {N(y.Count)}").ToList() : [];
    public IReadOnlyList<int> HourValues => Ready ? S.ByHour : [];
    public IReadOnlyList<string> HourTips => Ready ? S.ByHour.Select((v, h) => $"{h}:00 — {N(v)}").ToList() : [];
    public string HourPeak => Ready && S.ByHour.Count == 24 && S.ByHour.Max() > 0 ? $"чаще всего — в {S.ByHour.ToList().IndexOf(S.ByHour.Max())}:00" : "";

    // ---- люди ----

    public IReadOnlyList<PersonBar> Writers => Ready ? Bars(S.Participants, p => p.Count, p => $"{N(p.Count)} · {p.Share * 100:0} %") : [];
    public IReadOnlyList<PersonBar> Starters => Ready ? Bars(S.Participants.OrderByDescending(p => p.ConversationsStarted).ToList(), p => p.ConversationsStarted, p => $"{N(p.ConversationsStarted)} раз") : [];
    public string WritersNote
    {
        get
        {
            if (!Ready || S.Participants.Count == 0) return "";
            // Средняя по сообщениям с текстом: у участника она посчитана по ним же (вложения без подписи не в счёт)
            var avg = S.Participants.Sum(p => p.AverageLength * p.TextMessages) / Math.Max(1, S.Participants.Sum(p => p.TextMessages));
            var more = S.Participants.Count > 8 ? $"; показаны 8 из {S.Participants.Count}" : "";
            return $"в среднем {avg:0} знаков в сообщении{more}";
        }
    }

    static IReadOnlyList<PersonBar> Bars(IReadOnlyList<ParticipantStats> list, Func<ParticipantStats, int> value, Func<ParticipantStats, string> text)
    {
        var max = Math.Max(1, list.Count == 0 ? 1 : list.Max(value));
        return list.Take(8).Select(p => new PersonBar(new Avatar(p.Who.Initials, p.Who.ColorIndex), p.Who.Name, (double)value(p) / max, text(p))).ToList();
    }

    /* Пары с полоской (макет, решение 25): доля от самой частой пары */
    public IReadOnlyList<PairRow> Pairs => !Ready ? [] : S.ReplyPairs.Take(5).Select(p => new PairRow(new Avatar(p.From.Initials, p.From.ColorIndex), new Avatar(p.To.Initials, p.To.ColorIndex),
        $"{p.From.Name} → {p.To.Name}", N(p.Count), $"{First(p.From.Name)} → {First(p.To.Name)}", (double)p.Count / Math.Max(1, S.ReplyPairs[0].Count))).ToList();
    static string First(string name) => name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? name;
    public string SelfReplies => Ready ? N(S.SelfReplies) : "";

    public IReadOnlyList<SparkRow> Sparks
    {
        get
        {
            if (!Ready) return [];
            var scale = S.Participants.Count == 0 ? 1 : S.Participants.Max(p => p.Weekly.Count == 0 ? 0 : p.Weekly.Max());
            return S.Participants.Take(8).Select(p => new SparkRow(new Avatar(p.Who.Initials, p.Who.ColorIndex), p.Who.Name, p.Weekly, scale,
                p.Weekly.Count == 0 ? "" : $"пик {p.Weekly.Max()}")).ToList();
        }
    }

    public IReadOnlyList<int> ReplyBuckets => Ready ? S.ReplyBuckets : [];
    public IReadOnlyList<string> ReplyBucketTitles { get; } = ChatStats.ReplyBucketTitles;
    public string RepliesNote => Ready ? $"время до ответа на чужое сообщение, {Plural.Of(S.RepliesToOthers, "ответ", "ответа", "ответов")}" : "";
    public IReadOnlyList<RankRow> Fastest => Ready ? S.Participants.Where(p => p.MedianReply is not null).OrderBy(p => p.MedianReply).Take(2).Select(p => Rank(p.Who, Span(p.MedianReply!.Value))).ToList() : [];
    public IReadOnlyList<RankRow> Slowest => Ready ? S.Participants.Where(p => p.MedianReply is not null).OrderByDescending(p => p.MedianReply).Take(2).Select(p => Rank(p.Who, Span(p.MedianReply!.Value))).ToList() : [];
    /* Жаворонки и совы: полоски по общей шкале обоих списков, чтобы их можно было сравнить */
    int LarkOwlMax => Ready ? Math.Max(1, S.Participants.Select(p => Math.Max(p.Early, p.Late)).DefaultIfEmpty(1).Max()) : 1;
    public IReadOnlyList<RankRow> Larks => Ready ? S.Participants.Where(p => p.Early > 0).OrderByDescending(p => p.Early).Take(3).Select(p => Rank(p.Who, N(p.Early), (double)p.Early / LarkOwlMax)).ToList() : [];
    public IReadOnlyList<RankRow> Owls => Ready ? S.Participants.Where(p => p.Late > 0).OrderByDescending(p => p.Late).Take(3).Select(p => Rank(p.Who, N(p.Late), (double)p.Late / LarkOwlMax)).ToList() : [];
    public string Opener => Ready && S.Participants.MaxBy(p => p.DaysOpened) is { } o ? $"{o.Who.Name} · {Plural.Of(o.DaysOpened, "раз", "раза", "раз")}" : "";

    static RankRow Rank(Participant p, string v, double bar = -1) => new(new Avatar(p.Initials, p.ColorIndex), p.Name, v, bar);

    // ---- дни, паузы, длина ----

    /* Рекордные дни и паузы с полосками: доля от самого большого */
    public IReadOnlyList<TextRow> TopDays => !Ready ? [] : S.TopDays.Take(3).Select(d => new TextRow(Dates.Day(d.Day.ToDateTime(default), shortMonth: ManyYears, year: ManyYears) + d.Day.ToString(", ddd", Ru), N(d.Count), d.Day,
        (double)d.Count / Math.Max(1, S.TopDays[0].Count))).ToList();
    public IReadOnlyList<TextRow> Pauses => !Ready ? [] : S.LongestPauses.Select(p => new TextRow(Days(p.Start, p.End), Span(p.End - p.Start), DateOnly.FromDateTime(p.End),
        (p.End - p.Start).TotalSeconds / Math.Max(1, S.LongestPauses.Max(x => (x.End - x.Start).TotalSeconds)))).ToList();
    public IReadOnlyList<int> LengthBuckets => Ready ? S.LengthBuckets : [];
    public IReadOnlyList<string> LengthTitles { get; } = ChatStats.LengthBucketTitles.Select(t => t + " зн.").ToList();

    // ---- реакции, слова, медиа, ссылки ----

    public IReadOnlyList<string> ReactionChips => Ready ? S.ReactionsByEmoji.Take(8).Select(e => $"{e.Name} {N(e.Count)}").ToList() : [];
    public string ReactionsTotal => Ready ? $"всего {N(S.ReactionsTotal)}" : "";
    public IReadOnlyList<TopMessage> MostReacted => Ready ? S.MostReacted.Take(3).Select(r => new TopMessage(r.Message,
        r.Message.Author is { } a ? new Avatar(a.Initials, a.ColorIndex) : chat.Avatar, Short(r.Message.Preview), $"{r.Message.Author?.Name ?? chat.Chat.Name} · {r.Message.Date:d MMM yyyy}", N(r.Value))).ToList() : [];

    public IReadOnlyList<WordChip> Words
    {
        get
        {
            if (!Ready || S.Words.Count == 0) return [];
            var top = S.Words.Take(16).ToList();
            var max = top[0].Count;
            var min = top[^1].Count;
            return top.Select((w, i) => new WordChip(w.Name, 13 + 17.0 * (w.Count - min) / Math.Max(1, max - min), i % 2 == 0, $"{w.Name}: {N(w.Count)}")).ToList();
        }
    }

    public IReadOnlyList<string> Tags => Ready ? S.Hashtags.Take(10).Concat(S.Mentions.Take(4)).Select(t => $"{t.Name} {N(t.Count)}").ToList() : [];
    public IReadOnlyList<string> EmojiChips => Ready ? S.Emoji.Take(6).Select(e => $"{e.Name} {N(e.Count)}").ToList() : [];

    public IReadOnlyList<NamedBar> MediaRows
    {
        get
        {
            if (!Ready) return [];
            var items = S.ByKind.Where(k => k.Key is not (MessageKind.Text or MessageKind.Service)).ToList();
            var max = Math.Max(1, items.Count == 0 ? 1 : items.Max(k => k.Value));
            return items.Take(8).Select(k => new NamedBar(KindName(k.Key), (double)k.Value / max, N(k.Value))).ToList();
        }
    }

    public string MediaNote => Ready ? $"кроме текста ({N(S.ByKind.GetValueOrDefault(MessageKind.Text))})" : "";

    public IReadOnlyList<NamedBar> DomainRows
    {
        get
        {
            if (!Ready || S.Domains.Count == 0) return [];
            var max = S.Domains[0].Count;
            return S.Domains.Take(8).Select(d => new NamedBar(d.Name, (double)d.Count / max, N(d.Count))).ToList();
        }
    }

    public IReadOnlyList<TextRow> Misc => !Ready ? [] :
    [
        new("сообщений — ответы", $"{S.ReplyShare * 100:0} %", null),
        new("пересланных", N(S.ForwardedCount) + (S.ForwardSources.Count > 0 ? " · " + string.Join(", ", S.ForwardSources.Take(2).Select(f => f.Name)) : ""), null),
        new("изменено после отправки", $"{S.EditedShare * 100:0} %", null),
        new("со ссылками", N(S.LinkMessages), null),
        new("файлов не выгружено", N(S.MissingFiles), null),
    ];

    static string KindName(MessageKind k) => k switch
    {
        MessageKind.Photo => "Фото", MessageKind.Video => "Видео", MessageKind.VideoNote => "Кружки", MessageKind.Voice => "Голосовые",
        MessageKind.Audio => "Аудио", MessageKind.File => "Файлы", MessageKind.Sticker => "Стикеры", MessageKind.Animation => "GIF",
        MessageKind.Poll => "Опросы", MessageKind.Contact => "Контакты", MessageKind.Location => "Места", _ => k.ToString(),
    };

    static string Short(string s)
    {
        s = s.Replace('\n', ' ');
        return s.Length > 90 ? s[..89] + "…" : s;
    }

    // ---- переходы и выгрузка ----

    [RelayCommand]
    void OpenMessage(TopMessage? m)
    {
        if (m is null) return;
        chat.IsStatsOpen = false;
        chat.GoToMessage(m.Message.Index);
    }

    [RelayCommand]
    void OpenDay(TextRow? row)
    {
        if (row?.Day is not { } d || chat.Chat.Index.FirstOnOrAfter(d) is not { } m) return;
        chat.IsStatsOpen = false;
        chat.GoToMessage(m.Index);
    }

    [RelayCommand]
    void SearchWord(WordChip? w)
    {
        if (w is null) return;
        chat.IsStatsOpen = false;
        chat.Search.IsOpen = true;
        chat.Search.Text = w.Text;
    }

    [RelayCommand] void Close() => chat.IsStatsOpen = false;

    /* CSV для таблиц: «раздел,ключ,значение» (StatsExporter). Сохраняет оболочка через выбор файла */
    public string ToCsv()
    {
        using var w = new StringWriter();
        StatsExporter.Csv(w, S);
        return w.ToString();
    }

    public string FileStem => string.Concat(chat.Chat.Name.Split(Path.GetInvalidFileNameChars())).Trim() + " — статистика";
}

public sealed record PersonPick(Participant? Who, string Name)
{
    public override string ToString() => Name;
}

public sealed record Kpi(string Value, string Title, string Note, string? Delta = null)
{
    public bool HasDelta => Delta is not null;
}
public sealed record CompareRow(string Title, string Now, string Was, string Change);
public sealed record MonthChip(string Key, string Text, bool IsOn);
public sealed record MonthYear(string Year, IReadOnlyList<MonthChip> Months);
public sealed record PersonChip(PersonPick Pick, Avatar Avatar, string Name, bool IsOn);
public sealed record PersonBar(Avatar Avatar, string Name, double Value, string Text);
public sealed record NamedBar(string Name, double Value, string Text);
public sealed record PairRow(Avatar From, Avatar To, string Tip, string Count, string Names, double Bar);
public sealed record SparkRow(Avatar Avatar, string Name, IReadOnlyList<int> Values, int Scale, string Peak);
/* Bar - доля для полоски 0…1; отрицательная - строка без полоски */
public sealed record RankRow(Avatar Avatar, string Name, string Value, double Bar = -1)
{
    public bool HasBar => Bar >= 0;
}
public sealed record TextRow(string Name, string Value, DateOnly? Day, double Bar = -1)
{
    public bool HasBar => Bar >= 0;
}
public sealed record TopMessage(Message Message, Avatar Avatar, string Text, string Info, string Count);
public sealed record WordChip(string Text, double Size, bool Accent, string Tip);
