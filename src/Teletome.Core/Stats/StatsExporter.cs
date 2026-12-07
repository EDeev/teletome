using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Teletome.Core.Model;

namespace Teletome.Core;

/* Выгрузка статистики: CSV (одна длинная таблица «раздел, ключ, значение» — открывается в таблице как есть) и JSON
   (вся модель). Время — в минутах и часах числом, даты — ISO, чтобы таблица могла их сортировать и считать */
public static class StatsExporter
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Csv(TextWriter w, ChatStats s)
    {
        w.WriteLine("раздел,ключ,значение");
        void Row(string section, string key, object? value) =>
            w.WriteLine(string.Join(',', Exporter.Cell(section), Exporter.Cell(key), Exporter.Cell(Value(value))));

        Row("сводка", "сообщений", s.Total);
        Row("сводка", "служебных", s.ServiceCount);
        Row("сводка", "первое сообщение", s.First);
        Row("сводка", "последнее сообщение", s.Last);
        Row("сводка", "период с", s.PeriodFrom);
        Row("сводка", "период по", s.PeriodTo);
        Row("сводка", "дней в периоде", s.PeriodDays);
        Row("сводка", "дней с сообщениями", s.ActiveDays);
        Row("сводка", "в среднем в день", Math.Round(s.AveragePerDay, 2));
        Row("сводка", "в среднем в день с сообщениями", Math.Round(s.AveragePerActiveDay, 2));
        if (s.LongestStreak is { } st)
        {
            Row("сводка", "серия подряд (дней)", st.Days);
            Row("сводка", "серия с", st.From);
            Row("сводка", "серия по", st.To);
        }
        Row("сводка", "медиана ответа (минут)", Minutes(s.MedianReply));
        Row("сводка", "ответов", s.ReplyCount);
        Row("сводка", "доля ответов", Math.Round(s.ReplyShare, 4));
        Row("сводка", "ответов себе", s.SelfReplies);
        Row("сводка", "пересланных", s.ForwardedCount);
        Row("сводка", "правленых", s.EditedCount);
        Row("сводка", "ссылок", s.Links);
        Row("сводка", "сообщений со ссылками", s.LinkMessages);
        Row("сводка", "файлов не выгружено", s.MissingFiles);
        Row("сводка", "реакций", s.ReactionsTotal);

        foreach (var p in s.LongestPauses)
            Row("паузы (часов)", $"{p.Start:yyyy-MM-dd HH:mm} — {p.End:yyyy-MM-dd HH:mm}", Math.Round(p.Duration.TotalHours, 1));
        foreach (var d in s.ByDay) Row("по дням", d.Day.ToString("yyyy-MM-dd", Inv), d.Count);
        foreach (var d in s.ByWeek) Row("по неделям", d.Week.ToString("yyyy-MM-dd", Inv), d.Count);
        foreach (var d in s.ByMonth) Row("по месяцам", d.Month.ToString("yyyy-MM", Inv), d.Count);
        foreach (var d in s.ByYear) Row("по годам", d.Year.ToString(Inv), d.Count);
        for (var h = 0; h < s.ByHour.Count; h++) Row("по часам", h.ToString("00", Inv), s.ByHour[h]);
        string[] wd = ["пн", "вт", "ср", "чт", "пт", "сб", "вс"];
        for (var i = 0; i < s.ByWeekday.Count; i++) Row("по дням недели", wd[i], s.ByWeekday[i]);
        for (var d = 0; d < s.Heat.Count; d++)
            for (var h = 0; h < s.Heat[d].Count; h++) Row("день недели и час", $"{wd[d]} {h:00}:00", s.Heat[d][h]);

        foreach (var p in s.Participants)
        {
            var n = p.Who.Name;
            Row("участники: сообщений", n, p.Count);
            Row("участники: доля (%)", n, Math.Round(p.Share * 100, 1));
            Row("участники: средняя длина", n, Math.Round(p.AverageLength, 1));
            Row("участники: начал разговор", n, p.ConversationsStarted);
            Row("участники: открыл день", n, p.DaysOpened);
            Row("участники: ответов", n, p.Replies);
            Row("участники: медиана ответа (минут)", n, Minutes(p.MedianReply));
            Row("участники: до порога утра", n, p.Early);
            Row("участники: после порога вечера", n, p.Late);
            Row("участники: реакций получено", n, p.ReactionsReceived);
        }
        foreach (var p in s.ReplyPairs) Row("кто кому отвечает", $"{p.From.Name} → {p.To.Name}", p.Count);
        for (var i = 0; i < s.ReplyBuckets.Count; i++) Row("время ответа", ChatStats.ReplyBucketTitles[i], s.ReplyBuckets[i]);
        for (var i = 0; i < s.LengthBuckets.Count; i++) Row("длина сообщений (знаков)", ChatStats.LengthBucketTitles[i], s.LengthBuckets[i]);
        foreach (var m in s.LongestMessages) Row("самые длинные (знаков)", Ref(m.Message), m.Value);
        foreach (var d in s.TopDays) Row("рекордные дни", d.Day.ToString("yyyy-MM-dd", Inv), d.Count);
        foreach (var k in s.ByKind) Row("виды сообщений", k.Key.ToString().ToLowerInvariant(), k.Value);
        foreach (var x in s.ReactionsByEmoji) Row("реакции", x.Name, x.Count);
        foreach (var m in s.MostReacted) Row("больше всего реакций", Ref(m.Message), m.Value);
        foreach (var x in s.Domains) Row("сайты", x.Name, x.Count);
        foreach (var x in s.ForwardSources) Row("пересылки", x.Name, x.Count);
        foreach (var x in s.Words) Row("слова", x.Name, x.Count);
        foreach (var x in s.Hashtags) Row("хэштеги", x.Name, x.Count);
        foreach (var x in s.Mentions) Row("упоминания", x.Name, x.Count);
        foreach (var x in s.Emoji) Row("эмодзи в тексте", x.Name, x.Count);
    }

    static string Ref(Message m) => $"№{m.Id} {m.Date:yyyy-MM-dd} {m.Author?.Name}".TrimEnd();

    static double? Minutes(TimeSpan? t) => t is { } x ? Math.Round(x.TotalMinutes, 1) : null;

    static string Value(object? v) => v switch
    {
        null => "",
        DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", Inv),
        DateOnly d => d.ToString("yyyy-MM-dd", Inv),
        IFormattable f => f.ToString(null, Inv),
        _ => v.ToString() ?? "",
    };

    /* JSON всей модели: участники и сообщения — краткими карточками (номер, дата, автор), время — секундами */
    public static void Json(TextWriter w, ChatStats s) => w.WriteLine(JsonSerializer.Serialize(s, Options));

    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase), new SecondsConverter(), new PersonConverter(), new MessageConverter() },
    };

    sealed class SecondsConverter : JsonConverter<TimeSpan>
    {
        public override TimeSpan Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => TimeSpan.FromSeconds(r.GetDouble());
        public override void Write(Utf8JsonWriter w, TimeSpan v, JsonSerializerOptions o) => w.WriteNumberValue(Math.Round(v.TotalSeconds));
    }

    sealed class PersonConverter : JsonConverter<Participant>
    {
        public override Participant Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter w, Participant v, JsonSerializerOptions o)
        {
            w.WriteStartObject();
            w.WriteString("id", v.Id);
            w.WriteString("name", v.Name);
            w.WriteEndObject();
        }
    }

    sealed class MessageConverter : JsonConverter<Message>
    {
        public override Message Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter w, Message v, JsonSerializerOptions o)
        {
            w.WriteStartObject();
            w.WriteNumber("id", v.Id);
            w.WriteString("date", v.Date);
            if (v.Author is { } a) w.WriteString("author", a.Name);
            w.WriteString("preview", v.Preview.Length > 120 ? v.Preview[..120] + "…" : v.Preview);
            w.WriteEndObject();
        }
    }
}
