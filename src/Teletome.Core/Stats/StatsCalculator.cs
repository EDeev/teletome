using System.Globalization;
using System.Text;
using Teletome.Core.Model;

namespace Teletome.Core;

/* Подсчёт статистики за один-два прохода по сообщениям. Два набора: период — все сообщения периода (для участников и
   «кто начинает разговор»), выборка — период, суженный до участника (для остальных итогов) */
internal static class StatsCalculator
{
    public static ChatStats Compute(Chat chat, StatsQuery q)
    {
        var all = chat.Messages;
        DateOnly? from = null, to = null;
        if (chat.First is { } cf && chat.Last is { } cl)
        {
            var firstDay = DateOnly.FromDateTime(cf);
            var lastDay = DateOnly.FromDateTime(cl);
            from = q.Since is { } s && s > firstDay ? s : firstDay;
            to = q.Until is { } u && u < lastDay ? u : lastDay;
        }
        var hasPeriod = from is not null && to is not null && from <= to;

        bool InPeriod(Message m) => (q.Since is null || m.Day >= q.Since) && (q.Until is null || m.Day <= q.Until);
        var period = all.Where(m => !m.IsService && InPeriod(m)).ToList();
        var scope = q.ParticipantId is null ? period : period.Where(m => m.Author?.Id == q.ParticipantId).ToList();
        var service = q.ParticipantId is null ? all.Count(m => m.IsService && InPeriod(m)) : 0;

        // ---- календарь ----
        var dayCounts = new Dictionary<DateOnly, int>();
        var hours = new int[24];
        var weekdays = new int[7];
        var heat = Enumerable.Range(0, 7).Select(_ => new int[24]).ToArray();
        foreach (var m in scope)
        {
            dayCounts[m.Day] = dayCounts.GetValueOrDefault(m.Day) + 1;
            var wd = Weekday(m.Date);
            hours[m.Date.Hour]++;
            weekdays[wd]++;
            heat[wd][m.Date.Hour]++;
        }
        var byDay = new List<DayCount>();
        var byWeek = new List<WeekCount>();
        var byMonth = new List<MonthCount>();
        var byYear = new List<YearCount>();
        if (hasPeriod)
        {
            for (var d = from!.Value; d <= to!.Value; d = d.AddDays(1)) byDay.Add(new DayCount(d, dayCounts.GetValueOrDefault(d)));
            var weeks = new Dictionary<DateOnly, int>();
            foreach (var (d, n) in dayCounts) weeks[Monday(d)] = weeks.GetValueOrDefault(Monday(d)) + n;
            for (var w = Monday(from.Value); w <= to.Value; w = w.AddDays(7)) byWeek.Add(new WeekCount(w, weeks.GetValueOrDefault(w)));
            var months = new Dictionary<DateOnly, int>();
            foreach (var (d, n) in dayCounts) { var k = new DateOnly(d.Year, d.Month, 1); months[k] = months.GetValueOrDefault(k) + n; }
            for (var mo = new DateOnly(from.Value.Year, from.Value.Month, 1); mo <= to.Value; mo = mo.AddMonths(1))
                byMonth.Add(new MonthCount(mo, months.GetValueOrDefault(mo)));
            for (var y = from.Value.Year; y <= to.Value.Year; y++)
                byYear.Add(new YearCount(y, dayCounts.Where(x => x.Key.Year == y).Sum(x => x.Value)));
        }
        var periodDays = hasPeriod ? to!.Value.DayNumber - from!.Value.DayNumber + 1 : 0;
        var topDays = dayCounts.OrderByDescending(x => x.Value).ThenBy(x => x.Key).Take(q.Top).Select(x => new DayCount(x.Key, x.Value)).ToList();

        // ---- серия и паузы ----
        Streak? streak = null;
        DateOnly runStart = default, prev = default;
        var run = 0;
        foreach (var d in dayCounts.Keys.Order())
        {
            if (run > 0 && d.DayNumber == prev.DayNumber + 1) run++;
            else { run = 1; runStart = d; }
            prev = d;
            if (streak is null || run > streak.Days) streak = new Streak(run, runStart, d);
        }
        var pauses = new List<Pause>();
        for (var i = 1; i < scope.Count; i++) pauses.Add(new Pause(scope[i - 1].Date, scope[i].Date));
        var longestPauses = pauses.OrderByDescending(p => p.Duration).ThenBy(p => p.Start).Take(3).ToList();

        // ---- ответы по выборке ----
        var replyTimes = new List<TimeSpan>();
        var replyBuckets = new int[6];
        var pairs = new Dictionary<(Participant, Participant), int>();
        var replyCount = 0;
        var selfReplies = 0;
        foreach (var m in scope)
        {
            if (m.ReplyToId is not null) replyCount++;
            if (m.ReplyTo is { } t && m.Author is { } a && ReferenceEquals(t.Author, a)) selfReplies++;
            if (ReplyTime(m) is not { } span) continue;
            replyTimes.Add(span);
            replyBuckets[ReplyBucket(span)]++;
            if (m.Author is { } from1 && m.ReplyTo?.Author is { } to1) pairs[(from1, to1)] = pairs.GetValueOrDefault((from1, to1)) + 1;
        }

        // ---- остальные итоги по выборке ----
        var kinds = new Dictionary<MessageKind, int>();
        var lengthBuckets = new int[5];
        var lengths = new List<RankedMessage>();
        var forwards = new Dictionary<string, int>();
        var reactionsByEmoji = new Dictionary<string, int>();
        var reacted = new List<RankedMessage>();
        var domains = new Dictionary<string, int>();
        var words = new Dictionary<string, int>();
        var hashtags = new Dictionary<string, int>();
        var mentions = new Dictionary<string, int>();
        var emoji = new Dictionary<string, int>();
        int forwarded = 0, edited = 0, links = 0, linkMessages = 0, reactionsTotal = 0, missing = 0, media = 0;
        foreach (var m in scope)
        {
            kinds[m.Kind] = kinds.GetValueOrDefault(m.Kind) + 1;
            if (m.Kind != MessageKind.Text) media++;
            if (m is MediaMessage { File.IsMissing: true }) missing++;
            if (m.ForwardedFrom is { Length: > 0 } src) { forwarded++; forwards[src] = forwards.GetValueOrDefault(src) + 1; }
            if (m.Edited is not null) edited++;

            var text = m.Text.Plain.Trim();
            if (text.Length > 0)
            {
                lengthBuckets[LengthBucket(text.Length)]++;
                lengths.Add(new RankedMessage(m, text.Length));
                Words(m.Text, words, hashtags, mentions, emoji);
            }

            var total = 0;
            foreach (var r in m.Reactions)
            {
                total += r.Count;
                var key = r.IsCustom ? "★" : r.Emoji;
                reactionsByEmoji[key] = reactionsByEmoji.GetValueOrDefault(key) + r.Count;
            }
            if (total > 0) { reactionsTotal += total; reacted.Add(new RankedMessage(m, total)); }

            var any = false;
            foreach (var l in m.Text.Links) { links++; any = true; Domain(l.Target, domains); }
            foreach (var b in m.Buttons.SelectMany(r => r).Where(b => b.Url is not null)) { links++; any = true; Domain(b.Url, domains); }
            if (any) linkMessages++;
        }

        var people = Participants(period, q, hasPeriod, byWeek);
        return new ChatStats
        {
            Query = q,
            Total = scope.Count,
            ServiceCount = service,
            First = scope.Count > 0 ? scope[0].Date : null,
            Last = scope.Count > 0 ? scope[^1].Date : null,
            PeriodFrom = hasPeriod ? from : null,
            PeriodTo = hasPeriod ? to : null,
            PeriodDays = periodDays,
            ActiveDays = dayCounts.Count,
            AveragePerDay = periodDays > 0 ? (double)scope.Count / periodDays : 0,
            AveragePerActiveDay = dayCounts.Count > 0 ? (double)scope.Count / dayCounts.Count : 0,
            LongestStreak = streak,
            LongestPauses = longestPauses,
            MedianReply = Median(replyTimes),
            ByDay = byDay,
            ByWeek = byWeek,
            Heat = heat.Select(h => (IReadOnlyList<int>)h).ToList(),
            ByMonth = byMonth,
            ByYear = byYear,
            ByHour = hours,
            ByWeekday = weekdays,
            TopDays = topDays,
            Participants = people,
            Person = q.ParticipantId is null ? null : people.FirstOrDefault(p => p.Who.Id == q.ParticipantId),
            ReplyPairs = pairs.OrderByDescending(x => x.Value).ThenBy(x => x.Key.Item1.Name).ThenBy(x => x.Key.Item2.Name)
                .Select(x => new ReplyPair(x.Key.Item1, x.Key.Item2, x.Value)).ToList(),
            SelfReplies = selfReplies,
            ReplyCount = replyCount,
            ReplyShare = scope.Count > 0 ? (double)replyCount / scope.Count : 0,
            RepliesToOthers = replyTimes.Count,
            ReplyBuckets = replyBuckets,
            LengthBuckets = lengthBuckets,
            LongestMessages = lengths.OrderByDescending(x => x.Value).ThenBy(x => x.Message.Index).Take(q.Top).ToList(),
            ForwardedCount = forwarded,
            ForwardSources = Top(forwards, q.ListSize),
            EditedCount = edited,
            EditedShare = scope.Count > 0 ? (double)edited / scope.Count : 0,
            ByKind = kinds.OrderByDescending(x => x.Value).ThenBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value),
            MediaMessages = media,
            MissingFiles = missing,
            Links = links,
            LinkMessages = linkMessages,
            Domains = Top(domains, q.ListSize),
            ReactionsTotal = reactionsTotal,
            ReactionsByEmoji = Top(reactionsByEmoji, int.MaxValue),
            MostReacted = reacted.OrderByDescending(x => x.Value).ThenBy(x => x.Message.Index).Take(q.Top).ToList(),
            Words = Top(words, q.ListSize),
            Hashtags = Top(hashtags, q.ListSize),
            Mentions = Top(mentions, q.ListSize),
            Emoji = Top(emoji, q.ListSize),
        };
    }

    // ---- участники ----

    sealed class Person(Participant who, int weeks)
    {
        public Participant Who { get; } = who;
        public int Count, TextCount, Started, Opened, Replies, SelfReplies, Early, Late, Reactions;
        public long TextLength;
        public readonly List<TimeSpan> ReplyTimes = [];
        public readonly int[] ReplyBuckets = new int[6], ByHour = new int[24], ByWeekday = new int[7], Weekly = new int[weeks];
        public readonly Dictionary<MessageKind, int> Kinds = new();
        public readonly Dictionary<Participant, (int Out, int In)> Talks = new();
        public Message? First, Last;
    }

    static List<ParticipantStats> Participants(List<Message> period, StatsQuery q, bool hasPeriod, List<WeekCount> weeks)
    {
        var weekIndex = new Dictionary<DateOnly, int>();
        for (var i = 0; i < weeks.Count; i++) weekIndex[weeks[i].Week] = i;
        var people = new Dictionary<Participant, Person>();
        Person Get(Participant p)
        {
            if (!people.TryGetValue(p, out var x)) people[p] = x = new Person(p, weeks.Count);
            return x;
        }

        Message? previous = null;
        DateOnly? day = null;
        foreach (var m in period)
        {
            var newDay = m.Day != day;
            var starts = previous is null || m.Date - previous.Date >= q.ConversationGap;
            day = m.Day;
            previous = m;
            if (m.Author is not { } who) continue;
            var p = Get(who);
            p.Count++;
            if (starts) p.Started++;
            if (newDay) p.Opened++;
            p.First ??= m;
            p.Last = m;
            p.Kinds[m.Kind] = p.Kinds.GetValueOrDefault(m.Kind) + 1;
            p.ByHour[m.Date.Hour]++;
            p.ByWeekday[Weekday(m.Date)]++;
            if (m.Date.Hour < q.EarlyBeforeHour) p.Early++;
            if (m.Date.Hour >= q.LateFromHour) p.Late++;
            if (hasPeriod && weekIndex.TryGetValue(Monday(m.Day), out var wi)) p.Weekly[wi]++;
            p.Reactions += m.Reactions.Sum(r => r.Count);
            var text = m.Text.Plain.Trim();
            if (text.Length > 0) { p.TextCount++; p.TextLength += text.Length; }
            if (m.ReplyTo is { } target && target.Author is { } other)
            {
                if (ReferenceEquals(other, who)) p.SelfReplies++;
                else if (ReplyTime(m) is { } span)
                {
                    p.Replies++;
                    p.ReplyTimes.Add(span);
                    p.ReplyBuckets[ReplyBucket(span)]++;
                    var mine = p.Talks.GetValueOrDefault(other);
                    p.Talks[other] = (mine.Out + 1, mine.In);
                    var theirs = Get(other).Talks.GetValueOrDefault(who);
                    Get(other).Talks[who] = (theirs.Out, theirs.In + 1);
                }
            }
        }

        var attributed = people.Values.Sum(p => p.Count);
        return people.Values.Where(p => p.Count > 0)
            .OrderByDescending(p => p.Count).ThenBy(p => p.Who.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new ParticipantStats(
                p.Who, p.Count, attributed > 0 ? (double)p.Count / attributed : 0,
                p.TextCount > 0 ? (double)p.TextLength / p.TextCount : 0,
                p.Started, p.Opened, p.Replies, p.SelfReplies, Median(p.ReplyTimes), p.ReplyBuckets, p.Early, p.Late, p.Reactions,
                p.ByHour, p.ByWeekday, p.Weekly,
                p.Weekly.Length > 0 && p.Weekly.Max() > 0 ? PeakWeek(p.Weekly, weeks) : null,
                p.Kinds.OrderByDescending(x => x.Value).ThenBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value),
                p.Talks.Select(x => new Relation(x.Key, x.Value.Out, x.Value.In)).OrderByDescending(r => r.Total).ThenBy(r => r.With.Name).ToList(),
                p.First, p.Last, p.TextCount))
            .ToList();
    }

    static WeekCount PeakWeek(int[] weekly, List<WeekCount> weeks)
    {
        var best = 0;
        for (var i = 1; i < weekly.Length; i++) if (weekly[i] > weekly[best]) best = i;
        return new WeekCount(weeks[best].Week, weekly[best]);
    }

    // ---- мелочи ----

    static int Weekday(DateTime d) => ((int)d.DayOfWeek + 6) % 7;
    static DateOnly Monday(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    /* Время ответа на чужое сообщение из экспорта; на своё, на служебное и без цели — нет */
    static TimeSpan? ReplyTime(Message m)
    {
        if (m.ReplyTo is not { IsService: false } t || m.Author is not { } a || ReferenceEquals(t.Author, a)) return null;
        var span = m.Date - t.Date;
        return span < TimeSpan.Zero ? null : span;
    }

    static int ReplyBucket(TimeSpan t) =>
        t < TimeSpan.FromMinutes(5) ? 0 : t < TimeSpan.FromMinutes(30) ? 1 : t < TimeSpan.FromHours(2) ? 2
        : t < TimeSpan.FromHours(8) ? 3 : t < TimeSpan.FromHours(24) ? 4 : 5;

    static int LengthBucket(int n) => n < 10 ? 0 : n < 30 ? 1 : n < 60 ? 2 : n < 120 ? 3 : 4;

    static TimeSpan? Median(List<TimeSpan> list)
    {
        if (list.Count == 0) return null;
        var sorted = list.Order().ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : TimeSpan.FromTicks((sorted[mid - 1].Ticks + sorted[mid].Ticks) / 2);
    }

    static List<Named> Top(Dictionary<string, int> counts, int size) =>
        counts.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(size).Select(x => new Named(x.Key, x.Value)).ToList();

    /* Сайт ссылки: без «www.»; только http(s) — tg://, mailto: и подобное сайтом не считаются */
    static void Domain(string? url, Dictionary<string, int> domains)
    {
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) return;
        var host = u.Host.StartsWith("www.", StringComparison.Ordinal) ? u.Host[4..] : u.Host;
        if (host.Length > 0) domains[host] = domains.GetValueOrDefault(host) + 1;
    }

    // ---- слова, хэштеги, упоминания, эмодзи ----

    static void Words(FormattedText text, Dictionary<string, int> words, Dictionary<string, int> hashtags,
        Dictionary<string, int> mentions, Dictionary<string, int> emoji)
    {
        // Обычный текст соседних фрагментов (жирный, курсив, …) склеивается: граница оформления внутри слова — не граница слова
        var plain = new StringBuilder();
        void FlushPlain()
        {
            if (plain.Length == 0) return;
            Tokenize(plain.ToString(), words, emoji);
            plain.Clear();
        }
        foreach (var span in text.Spans)
        {
            if (span.Kind is SpanKind.Plain or SpanKind.Bold or SpanKind.Italic or SpanKind.Underline or SpanKind.Strikethrough
                or SpanKind.Spoiler or SpanKind.TextLink or SpanKind.Blockquote)
            {
                plain.Append(span.Text);
                continue;
            }
            FlushPlain();
            plain.Append(' ');
            switch (span.Kind)
            {
                case SpanKind.Hashtag:
                    Add(hashtags, span.Text.ToLowerInvariant());
                    break;
                case SpanKind.Mention:
                    Add(mentions, span.Text.ToLowerInvariant());
                    break;
                case SpanKind.Link or SpanKind.Email or SpanKind.Phone or SpanKind.MentionName or SpanKind.Cashtag or SpanKind.BotCommand
                    or SpanKind.BankCard or SpanKind.Code or SpanKind.Pre or SpanKind.CustomEmoji:
                    break;
                default:
                    Tokenize(span.Text, words, emoji);
                    break;
            }
        }
        FlushPlain();
    }

    static void Add(Dictionary<string, int> d, string key) => d[key] = d.GetValueOrDefault(key) + 1;

    /* Один проход по тексту: слова — из букв (внутри допустимы «-» и «'»), эмодзи — по графемам, чтобы «👍🏽» и семья
       «👨‍👩‍👧» были одним знаком, а не набором символов UTF-16 */
    static void Tokenize(string s, Dictionary<string, int> words, Dictionary<string, int> emoji)
    {
        s = StripUrls(s);
        var word = new StringBuilder();
        var letters = 0;
        void Flush()
        {
            while (word.Length > 0 && word[^1] is '-' or '\'') word.Length--;
            if (letters >= 3 && word.Length > 0)
            {
                var w = StopWords.Normalize(word.ToString());
                if (!StopWords.Contains(w)) Add(words, w);
            }
            word.Clear();
            letters = 0;
        }

        /* Графемы разбираются только там, где может быть эмодзи, — на обычных буквах строки не создаются (в канале на тысячи
           постов это основное время подсчёта) */
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (char.IsLetter(c))
            {
                word.Append(c);
                letters++;
                i++;
                while (i < s.Length && char.GetUnicodeCategory(s[i]) == UnicodeCategory.NonSpacingMark && s[i] != '\uFE0F' && s[i] != '\uFE0E') word.Append(s[i++]);
            }
            else if (char.IsHighSurrogate(c) || c >= '\u2190' || (i + 1 < s.Length && s[i + 1] is '\uFE0F' or '\u20E3' && (char.IsDigit(c) || c is '#' or '*' or '©' or '®')))
            {
                var len = StringInfo.GetNextTextElementLength(s.AsSpan(i));
                if (IsEmoji(s.AsSpan(i, len))) { Flush(); Add(emoji, s.Substring(i, len)); }
                else if (char.IsLetter(s, i)) { word.Append(s, i, len); letters++; }
                else Flush();
                i += len;
            }
            else if (c is '-' or '\'' or '’' && letters > 0) { word.Append(c == '’' ? '\'' : c); i++; }
            else { Flush(); i++; }
        }
        Flush();
    }

    /* Адреса, не размеченные Telegram (у старых экспортов): «https://…» и «www.…» */
    static string StripUrls(string s)
    {
        if (!s.Contains("://", StringComparison.Ordinal) && !s.Contains("www.", StringComparison.OrdinalIgnoreCase)) return s;
        var sb = new StringBuilder(s.Length);
        foreach (var part in s.Split(' '))
        {
            if (part.Contains("://", StringComparison.Ordinal) || part.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) continue;
            sb.Append(part).Append(' ');
        }
        return sb.ToString();
    }

    /* Графема — эмодзи, если начинается со знака из эмодзи-блоков или содержит выбор представления (FE0F) / рамку-клавишу (20E3).
       Обычные стрелки, «•», «™», «©» без FE0F эмодзи не считаются */
    internal static bool IsEmoji(ReadOnlySpan<char> element)
    {
        Rune.DecodeFromUtf16(element, out var first, out _);
        var r = first.Value;
        if (r is >= 0x1F000 and <= 0x1FAFF or >= 0x2600 and <= 0x27BF) return true;
        if (r is 0x2B50 or 0x2B55 or 0x2B1B or 0x2B1C or 0x231A or 0x231B or >= 0x23E9 and <= 0x23F3 or >= 0x23F8 and <= 0x23FA) return true;
        return element.Contains('️') || element.Contains('⃣');
    }
}
