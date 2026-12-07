using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Tests;

public sealed class StatsTests : IDisposable
{
    readonly List<string> temp = [];
    static string Data(string name) => Path.Combine(AppContext.BaseDirectory, "Data", name);
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    static Dictionary<string, object?> M(int id, string date, string from, string text, int? reply = null, object[]? entities = null,
        object[]? reactions = null) => new()
    {
        ["id"] = id, ["type"] = "message", ["date"] = $"2026-03-{date}", ["from"] = from == "user1" ? "Анна" : "Борис", ["from_id"] = from,
        ["text"] = text, ["text_entities"] = entities ?? [new { type = "plain", text }], ["reply_to_message_id"] = reply, ["reactions"] = reactions,
    };

    /* Ручной пример: сообщения, паузы, серия, ответы и реакции посчитаны на бумаге */
    async Task<Chat> Small()
    {
        var link = new { type = "link", text = "https://www.example.com/a" };
        object[] messages =
        [
            M(1, "02T09:00:00", "user1", "Привет всем"),
            M(2, "02T09:10:00", "user2", "Привет", reply: 1),
            M(3, "02T09:20:00", "user1", "Ответ", reply: 2),
            M(4, "03T10:00:00", "user2", "Доброе утро"),
            M(5, "03T10:03:00", "user1", "Ответ утром", reply: 4),
            M(6, "04T20:00:00", "user1", "Я сегодня 👍🏽 и 👨‍👩‍👧"),
            M(7, "04T20:30:00", "user1", "Ещё раз", reply: 6),
            M(8, "07T12:00:00", "user2", "https://www.example.com/a пятница пятница пятница",
                entities: [link, new { type = "plain", text = " пятница пятница пятница" }],
                reactions: [new { type = "emoji", count = 2, emoji = "👍" }, new { type = "custom_emoji", count = 1, document_id = "stickers/x.webp" }]),
        ];
        var root = Directory.CreateTempSubdirectory("teletome-stats-").FullName;
        temp.Add(root);
        File.WriteAllText(Path.Combine(root, "result.json"), JsonSerializer.Serialize(new { name = "Малый", type = "private_group", id = 7, messages }),
            new UTF8Encoding(false));
        return await ChatLoader.LoadAsync(root, Ct);
    }

    async Task<Chat> Group() => await ChatLoader.LoadAsync(Data("group"), Ct);

    [Fact]
    public async Task Totals_agree_across_every_breakdown()
    {
        using var chat = await Group();
        var s = ChatStats.Of(chat);
        Assert.Equal(chat.Messages.Count(m => !m.IsService), s.Total);
        Assert.Equal(7, s.ServiceCount);
        Assert.Equal(s.Total, s.ByHour.Sum());
        Assert.Equal(s.Total, s.ByWeekday.Sum());
        Assert.Equal(s.Total, s.Heat.Sum(d => d.Sum()));
        Assert.Equal(s.Total, s.ByDay.Sum(d => d.Count));
        Assert.Equal(s.Total, s.ByWeek.Sum(d => d.Count));
        Assert.Equal(s.Total, s.ByMonth.Sum(d => d.Count));
        Assert.Equal(s.Total, s.ByYear.Sum(d => d.Count));
        Assert.Equal(s.Total, s.ByKind.Values.Sum());
        Assert.Equal(s.Total, s.Participants.Sum(p => p.Count));
        Assert.Equal(s.RepliesToOthers, s.ReplyBuckets.Sum());
        Assert.True(s.LengthBuckets.Sum() <= s.Total);
        for (var d = 0; d < 7; d++) Assert.Equal(s.ByWeekday[d], s.Heat[d].Sum());
        for (var h = 0; h < 24; h++) Assert.Equal(s.ByHour[h], s.Heat.Sum(d => d[h]));
    }

    [Fact]
    public async Task Calendar_covers_the_period_without_holes()
    {
        using var chat = await Group();
        var s = ChatStats.Of(chat);
        Assert.Equal(s.PeriodDays, s.ByDay.Count);
        Assert.Equal(s.PeriodFrom, s.ByDay[0].Day);
        Assert.Equal(s.PeriodTo, s.ByDay[^1].Day);
        for (var i = 1; i < s.ByDay.Count; i++) Assert.Equal(s.ByDay[i - 1].Day.AddDays(1), s.ByDay[i].Day);
        Assert.Equal(s.ActiveDays, s.ByDay.Count(d => d.Count > 0));
        Assert.True(s.ByDay.Count > s.ActiveDays);   // в группе есть дни без сообщений — они в календаре с нулём
        Assert.All(s.ByWeek, w => Assert.Equal(DayOfWeek.Monday, w.Week.DayOfWeek));
        for (var i = 1; i < s.ByWeek.Count; i++) Assert.Equal(s.ByWeek[i - 1].Week.AddDays(7), s.ByWeek[i].Week);
        Assert.Equal(s.Total / (double)s.PeriodDays, s.AveragePerDay, 6);
    }

    [Fact]
    public async Task Participant_shares_add_up_to_one_hundred_percent()
    {
        using var chat = await Group();
        var s = ChatStats.Of(chat);
        Assert.Equal(6, s.Participants.Count);
        Assert.Equal(1.0, s.Participants.Sum(p => p.Share), 9);
        Assert.Equal(s.Participants.OrderByDescending(p => p.Count).Select(p => p.Who.Id), s.Participants.Select(p => p.Who.Id));
        Assert.True(s.Participants.Sum(p => p.ConversationsStarted) >= 1);
        Assert.Equal(s.ActiveDays, s.Participants.Sum(p => p.DaysOpened));
        Assert.All(s.Participants, p => Assert.Equal(p.Count, p.ByHour.Sum()));
        Assert.All(s.Participants, p => Assert.Equal(s.ByWeek.Count, p.Weekly.Count));
        Assert.All(s.Participants, p => Assert.Equal(p.Count, p.Weekly.Sum()));
        Assert.All(s.Participants, p => Assert.Equal(p.Replies, p.ReplyBuckets.Sum()));
    }

    [Fact]
    public async Task Streak_pauses_and_median_reply_on_a_hand_made_example()
    {
        using var chat = await Small();
        var s = ChatStats.Of(chat);
        Assert.Equal(8, s.Total);
        Assert.Equal((new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 7)), (s.PeriodFrom!.Value, s.PeriodTo!.Value));
        Assert.Equal(6, s.PeriodDays);
        Assert.Equal(4, s.ActiveDays);
        Assert.Equal(8 / 6.0, s.AveragePerDay, 9);

        Assert.Equal(new Streak(3, new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 4)), s.LongestStreak);

        Assert.Equal(3, s.LongestPauses.Count);
        Assert.Equal(new Pause(new DateTime(2026, 3, 4, 20, 30, 0), new DateTime(2026, 3, 7, 12, 0, 0)), s.LongestPauses[0]);
        Assert.Equal(TimeSpan.FromHours(63.5), s.LongestPauses[0].Duration);
        Assert.Equal(new TimeSpan(33, 57, 0), s.LongestPauses[1].Duration);
        Assert.Equal(new TimeSpan(24, 40, 0), s.LongestPauses[2].Duration);

        // ответы на чужое: №2 — 10 мин, №3 — 10 мин, №5 — 3 мин; №7 — самому себе, не считается
        Assert.Equal(4, s.ReplyCount);
        Assert.Equal(0.5, s.ReplyShare);
        Assert.Equal(3, s.RepliesToOthers);
        Assert.Equal(1, s.SelfReplies);
        Assert.Equal(TimeSpan.FromMinutes(10), s.MedianReply);
        Assert.Equal([1, 2, 0, 0, 0, 0], s.ReplyBuckets);   // 3 минуты — до 5 мин, два раза по 10 — в 5–30 мин
    }

    [Fact]
    public async Task Participants_in_the_hand_made_example()
    {
        using var chat = await Small();
        var s = ChatStats.Of(chat);
        var a = s.Participants.Single(p => p.Who.Id == "user1");
        var b = s.Participants.Single(p => p.Who.Id == "user2");
        Assert.Equal((5, 3), (a.Count, b.Count));
        Assert.Equal(("Анна", "Борис"), (a.Who.Name, b.Who.Name));
        Assert.Equal((2, 2), (a.ConversationsStarted, b.ConversationsStarted));
        Assert.Equal((2, 2), (a.DaysOpened, b.DaysOpened));
        Assert.Equal((3, 2), (a.Early, b.Early));
        Assert.Equal((2, 0), (a.Late, b.Late));
        Assert.Equal((2, 1), (a.Replies, b.Replies));
        Assert.Equal((1, 0), (a.SelfReplies, b.SelfReplies));
        Assert.Equal(TimeSpan.FromMinutes(6.5), a.MedianReply);   // 10 и 3 минуты
        Assert.Equal(TimeSpan.FromMinutes(10), b.MedianReply);
        Assert.Equal(3, b.ReactionsReceived);
        Assert.Equal(new WeekCount(new DateOnly(2026, 3, 2), 5), a.PeakWeek);
        Assert.Equal((2, 1), (s.ReplyPairs.Single(p => p.From == a.Who).Count, s.ReplyPairs.Single(p => p.From == b.Who).Count));
        var talk = a.TalksWith.Single();
        Assert.Equal((b.Who, 2, 1), (talk.With, talk.Out, talk.In));
        Assert.Equal(1, a.FirstMessage!.Id);
        Assert.Equal(7, a.LastMessage!.Id);
        // тепловая карта: понедельник 9:00 — три сообщения, суббота 12:00 — одно
        Assert.Equal(3, s.Heat[0][9]);
        Assert.Equal(1, s.Heat[5][12]);
        Assert.Equal(2, s.ByWeekday[2]);
    }

    [Fact]
    public async Task Conversation_gap_is_a_parameter()
    {
        using var chat = await Small();
        var strict = ChatStats.Of(chat, new StatsQuery { ConversationGap = TimeSpan.FromMinutes(5) });
        // при паузе от 5 минут новый разговор начинают №1, №2, №3, №4, №6, №7 (30 минут) и №8; №5 — через 3 минуты, не начало
        Assert.Equal(7, strict.Participants.Sum(p => p.ConversationsStarted));
        var lazy = ChatStats.Of(chat, new StatsQuery { ConversationGap = TimeSpan.FromDays(30) });
        Assert.Equal(1, lazy.Participants.Sum(p => p.ConversationsStarted));
        var late = ChatStats.Of(chat, new StatsQuery { EarlyBeforeHour = 10, LateFromHour = 12 });
        Assert.Equal(3, late.Participants.Sum(p => p.Early));   // 9:00, 9:10, 9:20
        Assert.Equal(3, late.Participants.Sum(p => p.Late));    // 20:00, 20:30, 12:00
    }

    [Fact]
    public async Task Reactions_links_words_and_emoji_graphemes()
    {
        using var chat = await Small();
        var s = ChatStats.Of(chat);
        Assert.Equal(3, s.ReactionsTotal);
        Assert.Equal([new Named("👍", 2), new Named("★", 1)], s.ReactionsByEmoji);
        Assert.Equal((8, 3), (s.MostReacted[0].Message.Id, s.MostReacted[0].Value));

        Assert.Equal([new Named("example.com", 1)], s.Domains);
        Assert.Equal((1, 1), (s.Links, s.LinkMessages));

        Assert.Equal(new Named("пятница", 3), s.Words[0]);
        Assert.DoesNotContain(s.Words, w => w.Name is "https" or "www" or "example" or "com");

        // 👍🏽 и семья — по одному знаку, а не по набору символов
        Assert.Equal(2, s.Emoji.Count);
        Assert.Contains(new Named("👍🏽", 1), s.Emoji);
        Assert.Contains(new Named("👨‍👩‍👧", 1), s.Emoji);
    }

    [Fact]
    public async Task Frequent_words_have_no_stop_words_and_are_normalized()
    {
        using var chat = await Group();
        var s = ChatStats.Of(chat);
        Assert.NotEmpty(s.Words);
        string[] stop = ["что", "это", "для", "как", "the", "and", "очень", "просто", "если", "еще", "ещё", "https"];
        Assert.DoesNotContain(s.Words, w => stop.Contains(w.Name));
        Assert.All(s.Words, w =>
        {
            Assert.True(w.Name.Length >= 3, w.Name);
            Assert.Equal(w.Name.ToLowerInvariant().Replace('ё', 'е'), w.Name);
        });
        Assert.Equal(s.Words.OrderByDescending(w => w.Count).Select(w => w.Count), s.Words.Select(w => w.Count));
    }

    [Fact]
    public async Task Words_ignore_case_yo_and_markup()
    {
        var root = Directory.CreateTempSubdirectory("teletome-stats-").FullName;
        temp.Add(root);
        object[] messages =
        [
            M(1, "02T09:00:00", "user1", "Ёлка ёлка ЕЛКА", entities: [new { type = "plain", text = "Ёлка ёлка ЕЛКА " }, new { type = "code", text = "секретныйкод" },
                new { type = "hashtag", text = "#Тег" }, new { type = "mention", text = "@Вася" }]),
            M(2, "02T09:05:00", "user1", "тег", entities: [new { type = "hashtag", text = "#тег" }]),
        ];
        File.WriteAllText(Path.Combine(root, "result.json"), JsonSerializer.Serialize(new { name = "x", type = "private_group", id = 1, messages }));
        using var chat = await ChatLoader.LoadAsync(root, Ct);
        var s = ChatStats.Of(chat);
        Assert.Equal([new Named("елка", 3)], s.Words);
        Assert.Equal([new Named("#тег", 2)], s.Hashtags);
        Assert.Equal([new Named("@вася", 1)], s.Mentions);
    }

    [Fact]
    public async Task Period_filter_narrows_everything()
    {
        using var chat = await Small();
        var s = ChatStats.Of(chat, new StatsQuery { Since = new DateOnly(2026, 3, 3), Until = new DateOnly(2026, 3, 4) });
        Assert.Equal(4, s.Total);
        Assert.Equal(2, s.PeriodDays);
        Assert.Equal(2, s.ByDay.Count);
        Assert.Equal(0, s.ServiceCount);
        Assert.Equal(new Streak(2, new DateOnly(2026, 3, 3), new DateOnly(2026, 3, 4)), s.LongestStreak);
        // период шире чата — берётся период самого чата
        var wide = ChatStats.Of(chat, new StatsQuery { Since = new DateOnly(2020, 1, 1), Until = new DateOnly(2030, 1, 1) });
        Assert.Equal(6, wide.PeriodDays);
        var none = ChatStats.Of(chat, new StatsQuery { Since = new DateOnly(2027, 1, 1) });
        Assert.Equal(0, none.Total);
        Assert.Empty(none.ByDay);
        Assert.Null(none.MedianReply);
    }

    [Fact]
    public async Task Participant_filter_gives_the_same_model_for_his_messages_plus_personal_numbers()
    {
        using var chat = await Group();
        var all = ChatStats.Of(chat);
        var who = chat.Participants[1];
        var s = ChatStats.Of(chat, new StatsQuery { ParticipantId = who.Id });
        Assert.Equal(who.MessageCount, s.Total);
        Assert.Equal(s.Total, s.ByHour.Sum());
        Assert.Equal(s.Total, s.ByDay.Sum(d => d.Count));
        Assert.Equal(all.PeriodDays, s.ByDay.Count);   // календарь тот же, что у чата
        Assert.Equal(all.ByWeek.Count, s.ByWeek.Count);
        Assert.Equal(6, s.Participants.Count);          // остальные участники остаются — на их фоне видно, кто он
        Assert.NotNull(s.Person);
        Assert.Equal(who.Id, s.Person!.Who.Id);
        Assert.Equal(all.Participants.Single(p => p.Who.Id == who.Id).ConversationsStarted, s.Person.ConversationsStarted);
        Assert.Equal(s.Total, s.Person.Count);
        Assert.Equal(s.Total, s.ByKind.Values.Sum());
        Assert.Null(ChatStats.Of(chat).Person);
        var nobody = ChatStats.Of(chat, new StatsQuery { ParticipantId = "user0" });
        Assert.Equal(0, nobody.Total);
        Assert.Null(nobody.Person);
    }

    [Fact]
    public async Task Records_are_ranked_and_limited_by_top()
    {
        using var chat = await Group();
        var s = ChatStats.Of(chat, new StatsQuery { Top = 3 });
        Assert.Equal(3, s.TopDays.Count);
        Assert.Equal(s.TopDays.OrderByDescending(d => d.Count).Select(d => d.Count), s.TopDays.Select(d => d.Count));
        Assert.Equal(s.ByDay.Max(d => d.Count), s.TopDays[0].Count);
        Assert.Equal(3, s.LongestMessages.Count);
        Assert.Equal(s.LongestMessages.Max(m => m.Value), s.LongestMessages[0].Value);
        Assert.Equal(s.LongestMessages[0].Value, s.LongestMessages[0].Message.Text.Plain.Trim().Length);
        Assert.True(s.MostReacted.Count <= 3);
        Assert.Equal(s.ReactionsTotal, chat.Messages.Where(m => !m.IsService).Sum(m => m.Reactions.Sum(r => r.Count)));
        Assert.Equal(s.ReactionsTotal, s.ReactionsByEmoji.Sum(r => r.Count));
    }

    [Fact]
    public async Task Channel_stats_count_years_hours_domains_hashtags_and_reactions()
    {
        using var chat = await ChatLoader.LoadAsync(Data("channel"), Ct);
        var s = ChatStats.Of(chat);
        Assert.Equal(chat.Messages.Count(m => !m.IsService), s.Total);
        Assert.Equal(s.Total, s.ByYear.Sum(y => y.Count));
        Assert.Equal(s.Total, s.ByHour.Sum());
        Assert.Equal(s.ReactionsTotal, s.ReactionsByEmoji.Sum(r => r.Count));
        Assert.Equal(1, s.Participants.Count(p => p.Who.IsChannel));
    }

    [Fact]
    public async Task Whole_statistics_are_fast()
    {
        using var chat = await Group();
        ChatStats.Of(chat);   // прогрев
        var watch = Stopwatch.StartNew();
        ChatStats.Of(chat);
        Assert.True(watch.ElapsedMilliseconds < 200, $"{watch.ElapsedMilliseconds} мс");
    }

    [Fact]
    public async Task Csv_and_json_exports_carry_the_numbers()
    {
        using var chat = await Small();
        var s = ChatStats.Of(chat);
        var csv = new StringWriter();
        StatsExporter.Csv(csv, s);
        var lines = csv.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
        Assert.Equal("раздел,ключ,значение", lines[0]);
        Assert.Contains("сводка,сообщений,8", lines);
        Assert.Contains("сводка,серия подряд (дней),3", lines);
        Assert.Contains("по годам,2026,8", lines);
        Assert.Contains("участники: сообщений,Анна,5", lines);
        Assert.Contains("кто кому отвечает,Анна → Борис,2", lines);
        Assert.Contains("реакции,★,1", lines);
        Assert.Equal(7 * 24, lines.Count(l => l.StartsWith("день недели и час,", StringComparison.Ordinal)));

        var json = new StringWriter();
        StatsExporter.Json(json, s);
        using var doc = JsonDocument.Parse(json.ToString());
        var root = doc.RootElement;
        Assert.Equal(8, root.GetProperty("total").GetInt32());
        Assert.Equal(600, root.GetProperty("medianReply").GetInt32());   // секунды
        Assert.Equal("Анна", root.GetProperty("participants")[0].GetProperty("who").GetProperty("name").GetString());
        Assert.Equal(8, root.GetProperty("mostReacted")[0].GetProperty("message").GetProperty("id").GetInt32());
        Assert.Equal(7, root.GetProperty("heat").GetArrayLength());
    }

    static (int Code, string Out, string Err) Cli(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = Teletome.Cli.CliApp.Run(args, o, e, openWindow: _ => true);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public void Cli_stats_text_json_csv_and_filters()
    {
        var (code, text, _) = Cli("stats", Data("group"));
        Assert.Equal(0, code);
        Assert.Contains("Участники", text);
        Assert.Contains("Как быстро отвечают", text);
        Assert.Contains("Когда пишут", text);

        var (_, json, _) = Cli("stats", Data("group"), "--json");
        using (var doc = JsonDocument.Parse(json)) Assert.True(doc.RootElement.GetProperty("total").GetInt32() > 300);

        var (_, csv, _) = Cli("stats", Data("group"), "--csv");
        Assert.StartsWith("раздел,ключ,значение", csv);

        var file = Path.Combine(Directory.CreateTempSubdirectory("teletome-out-").FullName, "stats.csv");
        temp.Add(Path.GetDirectoryName(file)!);
        var (okFile, _, err) = Cli("stats", Data("group"), "--csv", "--out", file);
        Assert.Equal(0, okFile);
        Assert.Contains("выгружена", err);
        Assert.StartsWith("﻿раздел", File.ReadAllText(file));

        var (_, one, _) = Cli("stats", Data("group"), "--from", "Анна", "--since", "2026-09-10", "--json");
        using var d2 = JsonDocument.Parse(one);
        Assert.True(d2.RootElement.GetProperty("total").GetInt32() < 387);
        Assert.Equal("Анна Ветрова", d2.RootElement.GetProperty("person").GetProperty("who").GetProperty("name").GetString());

        Assert.Equal(1, Cli("stats", Data("group"), "--from", "Несуществующий").Code);
        Assert.Equal(1, Cli("stats", Data("group"), "--csv", "--json").Code);
    }

    public void Dispose()
    {
        foreach (var d in temp) try { Directory.Delete(d, true); } catch (IOException) { }
    }
}
