using System.Globalization;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Cli;

/* Вывод `teletome stats`: сводка, участники, время, ответы, длина, реакции, слова, сайты — компактно, с полосками */
static partial class Format
{
    const string Blocks = " ▁▂▃▄▅▆▇█";
    static readonly string[] WeekdayShort = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"];

    static string Spark(IEnumerable<int> values)
    {
        var list = values.ToList();
        var max = list.Count == 0 ? 0 : list.Max();
        return string.Concat(list.Select(v => max == 0 || v == 0 ? ' ' : Blocks[Math.Max(1, (int)Math.Round(8.0 * v / max))]));
    }

    static string Dur(TimeSpan t) =>
        t.TotalDays >= 1 ? $"{(int)t.TotalDays} д {t.Hours} ч" : t.TotalHours >= 1 ? $"{(int)t.TotalHours} ч {t.Minutes} мин" : $"{Math.Max(1, (int)Math.Round(t.TotalMinutes))} мин";

    static string Pct(double share) => (share * 100).ToString("0", Ru) + " %";

    static string ShortDay(DateOnly d) => d.ToString("d MMM yyyy", Ru);

    static void Section(TextWriter o, string title)
    {
        o.WriteLine();
        o.WriteLine(title);
    }

    static void Ranking(TextWriter o, IReadOnlyList<Named> list, int take, int width = 30)
    {
        var max = list.Count == 0 ? 0 : list.Max(x => x.Count);
        foreach (var x in list.Take(take)) o.WriteLine($"  {Cut(x.Name, width).PadRight(width)} {Num(x.Count),8}  {Bar(x.Count, max)}");
    }

    public static void Stats(TextWriter o, Chat chat, ChatStats s)
    {
        var who = s.Person is { } person ? $" · {person.Who.Name}" : "";
        o.WriteLine($"{chat.Name}{who}: {Num(s.Total)} {(chat.IsChannel ? "постов" : "сообщений")}" + (s.ServiceCount > 0 ? $" (+ служебных {Num(s.ServiceCount)})" : "") +
                    (s.PeriodFrom is { } f && s.PeriodTo is { } l ? $", {ShortDay(f)} — {ShortDay(l)}" : ""));
        if (s.Total == 0) { o.WriteLine("В этом периоде сообщений нет."); return; }

        o.WriteLine($"  дней с сообщениями {Num(s.ActiveDays)} из {Num(s.PeriodDays)} · в среднем {s.AveragePerDay.ToString("0.0", Ru)} в день ({s.AveragePerActiveDay.ToString("0.0", Ru)} в день с сообщениями)");
        if (s.LongestStreak is { } st) o.WriteLine($"  серия подряд {st.Days} {Plural(st.Days, "день", "дня", "дней")}: {ShortDay(st.From)} — {ShortDay(st.To)}");
        if (s.LongestPauses.Count > 0)
            o.WriteLine("  долгие паузы " + string.Join("; ", s.LongestPauses.Select(p => $"{ShortDay(DateOnly.FromDateTime(p.Start))} — {ShortDay(DateOnly.FromDateTime(p.End))} ({Dur(p.Duration)})")));
        if (s.MedianReply is { } med) o.WriteLine($"  медиана ответа {Dur(med)} по {Num(s.RepliesToOthers)} {Plural(s.RepliesToOthers, "ответу", "ответам", "ответам")}");
        o.WriteLine($"  ответов {Num(s.ReplyCount)} ({Pct(s.ReplyShare)}), пересланных {Num(s.ForwardedCount)}, правленых {Num(s.EditedCount)} ({Pct(s.EditedShare)})" +
                    $", со ссылками {Num(s.LinkMessages)}" + (s.MissingFiles > 0 ? $", файлов не выгружено {Num(s.MissingFiles)}" : ""));

        if (s.Participants.Count > 1 || s.Person is not null)
        {
            Section(o, "Участники                    сообщ. доля длина начал  день  ответ      реакции");
            var max = s.Participants.Max(p => p.Count);
            foreach (var p in s.Participants.Take(15))
                o.WriteLine($"  {Cut(p.Who.Name, 28),-28} {Num(p.Count),8} {Pct(p.Share),5} {p.AverageLength,5:0}  {p.ConversationsStarted,5} {p.DaysOpened,5}  " +
                            $"{(p.MedianReply is { } m ? Dur(m) : "—"),10} {Num(p.ReactionsReceived),7}  {Bar(p.Count, max)}");
            if (s.Participants.Count > 15) o.WriteLine($"  … и ещё {s.Participants.Count - 15}");
            var early = s.Participants.Where(p => p.Early > 0).OrderByDescending(p => p.Early).Take(3).ToList();
            var late = s.Participants.Where(p => p.Late > 0).OrderByDescending(p => p.Late).Take(3).ToList();
            o.WriteLine($"  жаворонки (до {s.Query.EarlyBeforeHour}:00) " + string.Join(", ", early.Select(p => $"{FirstName(p.Who)} {p.Early}")) +
                        $" · совы (с {s.Query.LateFromHour}:00) " + string.Join(", ", late.Select(p => $"{FirstName(p.Who)} {p.Late}")));
            if (s.ReplyPairs.Count > 0 || s.SelfReplies > 0)
            {
                Section(o, "Кто кому отвечает" + (s.SelfReplies > 0 ? $" (себе — {Num(s.SelfReplies)})" : ""));
                foreach (var p in s.ReplyPairs.Take(5)) o.WriteLine($"  {Cut(p.From.Name, 24),-24} → {Cut(p.To.Name, 24),-24} {Num(p.Count),6}");
            }
            if (s.Person is { TalksWith.Count: > 0 } pr)
            {
                Section(o, "С кем общается (ответы в обе стороны)");
                foreach (var r in pr.TalksWith.Take(5)) o.WriteLine($"  {Cut(r.With.Name, 28),-28} {Num(r.Total),6}  (он ответил {r.Out}, ему ответили {r.In})");
            }
        }

        if (s.RepliesToOthers > 0)
        {
            Section(o, "Как быстро отвечают");
            var max = s.ReplyBuckets.Max();
            for (var i = 0; i < s.ReplyBuckets.Count; i++) o.WriteLine($"  {ChatStats.ReplyBucketTitles[i],-12} {Num(s.ReplyBuckets[i]),8}  {Bar(s.ReplyBuckets[i], max)}");
        }

        Section(o, "Когда пишут");
        o.WriteLine("  по часам  0" + new string(' ', 10) + "12" + new string(' ', 10) + "23");
        o.WriteLine("            " + Spark(s.ByHour));
        o.WriteLine("  по дням   " + string.Join("  ", WeekdayShort.Select((d, i) => $"{d} {Num(s.ByWeekday[i])}")));
        var peak = s.ByHour.Select((n, h) => (n, h)).MaxBy(x => x.n);
        var cell = (d: 0, h: 0, n: -1);
        for (var d = 0; d < 7; d++) for (var h = 0; h < 24; h++) if (s.Heat[d][h] > cell.n) cell = (d, h, s.Heat[d][h]);
        o.WriteLine($"  чаще всего в {peak.h}:00–{peak.h + 1}:00 ({Num(peak.n)}); пик недели — {WeekdayShort[cell.d]} в {cell.h}:00 ({Num(cell.n)})");
        if (s.ByWeek.Count > 0)
        {
            var best = s.ByWeek.MaxBy(w => w.Count)!;
            o.WriteLine($"  по неделям {Spark(s.ByWeek.TakeLast(60).Select(w => w.Count))}  (лучшая — с {ShortDay(best.Week)}: {Num(best.Count)})");
        }
        if (s.ByYear.Count > 1)
        {
            var max = s.ByYear.Max(y => y.Count);
            Section(o, "По годам");
            foreach (var y in s.ByYear) o.WriteLine($"  {y.Year,-10} {Num(y.Count),8}  {Bar(y.Count, max)}");
        }
        {
            var max = s.ByMonth.Count > 0 ? s.ByMonth.Max(x => x.Count) : 1;
            Section(o, "По месяцам");
            foreach (var m in s.ByMonth.TakeLast(24)) o.WriteLine($"  {m.Month.ToString("MMM yyyy", Ru),-10} {Num(m.Count),8}  {Bar(m.Count, max)}");
            if (s.ByMonth.Count > 24) o.WriteLine($"  (показаны последние 24 из {s.ByMonth.Count} месяцев)");
        }
        o.WriteLine("  рекордные дни " + string.Join(", ", s.TopDays.Select(d => $"{LongDay(d.Day)} ({Num(d.Count)})")));

        Section(o, "Длина сообщений, знаков");
        {
            var max = s.LengthBuckets.Max();
            for (var i = 0; i < s.LengthBuckets.Count; i++) o.WriteLine($"  {ChatStats.LengthBucketTitles[i],-12} {Num(s.LengthBuckets[i]),8}  {Bar(s.LengthBuckets[i], max)}");
            foreach (var m in s.LongestMessages.Take(3)) o.WriteLine($"  самое длинное №{m.Message.Id}: {Num(m.Value)} — {Cut(m.Message.Preview.Replace('\n', ' '), 60)}");
        }

        Section(o, "Виды сообщений");
        foreach (var (k, n) in s.ByKind) o.WriteLine($"  {Title(k),-28} {Num(n),8}");

        if (s.ReactionsTotal > 0)
        {
            Section(o, $"Реакции: всего {Num(s.ReactionsTotal)}");
            o.WriteLine("  " + string.Join("  ", s.ReactionsByEmoji.Take(8).Select(x => $"{x.Name} {Num(x.Count)}")));
            foreach (var m in s.MostReacted.Take(3)) o.WriteLine($"  {Num(m.Value),6}  №{m.Message.Id} {LongDay(m.Message.Day)} — {Cut(m.Message.Preview.Replace('\n', ' '), 50)}");
        }
        if (s.Domains.Count > 0)
        {
            Section(o, $"Сайты (ссылок {Num(s.Links)} в {Num(s.LinkMessages)} {Plural(s.LinkMessages, "сообщении", "сообщениях", "сообщениях")})");
            Ranking(o, s.Domains, 8);
        }
        if (s.Hashtags.Count > 0) { Section(o, "Хэштеги"); Ranking(o, s.Hashtags, 8); }
        if (s.Mentions.Count > 0) { Section(o, "Упоминания"); Ranking(o, s.Mentions, 5); }
        if (s.ForwardSources.Count > 0) { Section(o, "Пересланы из"); Ranking(o, s.ForwardSources, 5); }
        if (s.Words.Count > 0)
        {
            Section(o, "Частые слова");
            o.WriteLine("  " + string.Join(", ", s.Words.Take(20).Select(w => $"{w.Name} {w.Count}")));
        }
        if (s.Emoji.Count > 0)
        {
            Section(o, "Эмодзи в тексте");
            o.WriteLine("  " + string.Join("  ", s.Emoji.Take(10).Select(x => $"{x.Name} {x.Count}")));
        }
    }

    static string FirstName(Participant p) => p.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? p.Name;
}
