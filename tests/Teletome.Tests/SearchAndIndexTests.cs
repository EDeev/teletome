using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Tests;

public sealed class SearchAndIndexTests
{
    static CancellationToken Ct => TestContext.Current.CancellationToken;
    static Chat Group => ChatLoader.LoadAsync(Path.Combine(AppContext.BaseDirectory, "Data", "group"), Ct).GetAwaiter().GetResult();

    [Fact]
    public void Calendar_days_are_sorted_and_go_to_date_finds_the_nearest_day_after_a_gap()
    {
        using var chat = Group;
        var days = chat.Index.Days;
        Assert.Equal(days.Order(), days);
        Assert.Equal(chat.Messages.Select(m => m.Day).Distinct().Count(), days.Count);
        var gap = Enumerable.Range(0, 90).Select(i => new DateOnly(2026, 9, 1).AddDays(i)).First(d => !days.Contains(d));
        var next = chat.Index.FirstOnOrAfter(gap)!;
        Assert.Equal(days.First(d => d > gap), next.Day);
        Assert.Equal(0, chat.Index.MessagesOn(gap));
        Assert.Same(chat.Messages[0], chat.Index.FirstOnOrAfter(new DateOnly(2000, 1, 1)));
        Assert.Same(chat.Messages[^1], chat.Index.FirstOnOrAfter(new DateOnly(2100, 1, 1)));
        Assert.Equal(new DateOnly(2026, 9, 1), chat.Index.Months[0]);
    }

    [Fact]
    public void Media_sections_hold_the_right_kinds_and_links_include_buttons()
    {
        using var chat = Group;
        Assert.All(chat.Index.Media(MediaSection.Photos), m => Assert.Equal(MessageKind.Photo, m.Kind));
        Assert.All(chat.Index.Media(MediaSection.Videos), m => Assert.Contains(m.Kind, new[] { MessageKind.Video, MessageKind.Animation, MessageKind.VideoNote }));
        Assert.Equal(chat.Messages.Count(m => m.Kind == MessageKind.Voice), chat.Index.Media(MediaSection.Voice).Count);
        Assert.Contains(chat.Index.Links, l => l.Url == "https://example.com/news/sdacha" && l.Text == "в объявлении");
        Assert.Contains(chat.Index.Links, l => l.Url == "mailto:group@example.com" || l.Url == "https://example.org/rules");
    }

    [Fact]
    public void Search_ignores_case_and_treats_yo_as_ye_and_returns_highlight_ranges()
    {
        using var chat = Group;
        var hits = ChatSearch.Run(chat, new SearchQuery { Text = "ПЯТНИЦ" }, Ct);
        Assert.NotEmpty(hits);
        foreach (var h in hits)
        {
            var (start, len) = h.Ranges[0];
            Assert.Equal("пятниц", ChatSearch.Searchable(h.Message).Substring(start, len), ignoreCase: true);
        }
        var yo = ChatSearch.Run(chat, new SearchQuery { Text = "ещё" }, Ct);
        var ye = ChatSearch.Run(chat, new SearchQuery { Text = "еще" }, Ct);
        Assert.NotEmpty(yo);
        Assert.Equal(yo.Select(h => h.Message.Id), ye.Select(h => h.Message.Id));
        Assert.Empty(ChatSearch.Run(chat, new SearchQuery { Text = "ПЯТНИЦ", MatchCase = true }, Ct));
    }

    [Fact]
    public void Yo_folding_is_a_separate_option_and_word_forms_find_other_endings()
    {
        using var chat = Group;
        var folded = ChatSearch.Run(chat, new SearchQuery { Text = "еще" }, Ct);
        var exact = ChatSearch.Run(chat, new SearchQuery { Text = "еще", FoldYo = false }, Ct);
        Assert.True(folded.Count > exact.Count);   // без склейки «еще» не находит «ещё»
        Assert.NotEmpty(ChatSearch.Run(chat, new SearchQuery { Text = "ЕЩЁ", MatchCase = false, FoldYo = true }, Ct));

        Assert.Equal("отчет", ChatSearch.Stem("отчета"));
        Assert.Equal("отчёт", ChatSearch.Stem("отчёт"));
        Assert.Equal("пятниц", ChatSearch.Stem("пятницу"));
        Assert.Null(ChatSearch.Stem("пары"));          // короткое слово — без форм
        Assert.Null(ChatSearch.Stem("два слова"));
        var plain = ChatSearch.Run(chat, new SearchQuery { Text = "пятницу" }, Ct);
        var forms = ChatSearch.Run(chat, new SearchQuery { Text = "пятницу", WordForms = true }, Ct);
        Assert.True(forms.Count > plain.Count);
        foreach (var h in forms)
            foreach (var (start, len) in h.Ranges)
            {
                var word = ChatSearch.Searchable(h.Message).Substring(start, len);
                Assert.StartsWith("пятниц", word, StringComparison.OrdinalIgnoreCase);   // подсвечено слово целиком
                Assert.True(word.All(char.IsLetter));
            }
    }

    [Fact]
    public void Media_format_is_known_only_for_plain_containers_so_a_playlist_never_reaches_the_player()
    {
        static byte[] B(string ascii, params byte[] head) => [.. head, .. System.Text.Encoding.ASCII.GetBytes(ascii)];
        Assert.Equal("mp4", MediaFormat.Demux(B("ftypisom", 0, 0, 0, 0x20)));
        Assert.Equal("mkv", MediaFormat.Demux(new byte[] { 0x1A, 0x45, 0xDF, 0xA3, 1, 2 }));
        Assert.Equal("ogg", MediaFormat.Demux(B("OggS\0\u0002")));
        Assert.Equal("es", MediaFormat.Demux(B("ID3\u0004")));
        Assert.Equal("wav", MediaFormat.Demux(B("RIFF\0\0\0\0WAVE")));
        // HLS-плейлист под видом GIF, текст, пустой файл — не распознаются, встроенный плеер их не играет
        Assert.Null(MediaFormat.Demux(B("#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=128000\nhttp://example.com/a.m3u8")));
        Assert.Null(MediaFormat.Demux(B("GIF89a")));
        Assert.Null(MediaFormat.Demux(ReadOnlySpan<byte>.Empty));
        using var s = new MemoryStream(B("ftypmp42", 0, 0, 0, 0x18));
        Assert.Equal("mp4", MediaFormat.Demux(s));
    }

    [Fact]
    public void Regex_search_works_and_a_bad_pattern_is_a_clear_error()
    {
        using var chat = Group;
        Assert.NotEmpty(ChatSearch.Run(chat, new SearchQuery { Text = @"\d{1,2}:\d{2}", Regex = true }, Ct));
        Assert.Contains("регулярное", Assert.Throws<SearchException>(() => ChatSearch.Run(chat, new SearchQuery { Text = "(", Regex = true }, Ct)).Message);
    }

    [Fact]
    public void Filters_by_author_period_and_kind_combine()
    {
        using var chat = Group;
        var anna = chat.Participants.First(p => p.Name == "Анна Ветрова");
        var q = new SearchQuery { AuthorId = anna.Id, Since = new DateOnly(2026, 10, 1), Until = new DateOnly(2026, 10, 31) };
        var hits = ChatSearch.Run(chat, q, Ct);
        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Same(anna, h.Message.Author));
        Assert.All(hits, h => Assert.Equal(10, h.Message.Date.Month));
        var lastDay = ChatSearch.Run(chat, new SearchQuery { Since = chat.Index.Days[^1], Until = chat.Index.Days[^1] }, Ct);
        Assert.Equal(chat.Index.MessagesOn(chat.Index.Days[^1]), lastDay.Count);
        var voice = ChatSearch.Run(chat, new SearchQuery { Kinds = new HashSet<MessageKind> { MessageKind.Voice } }, Ct);
        Assert.Equal(chat.Index.Media(MediaSection.Voice).Count, voice.Count);
        Assert.All(ChatSearch.Run(chat, new SearchQuery { WithLinks = true }, Ct), h => Assert.True(h.Message.Text.Links.Any() || h.Message.Buttons.Count > 0));
    }

    [Fact]
    public void Search_reports_progress_and_completion_events_and_can_be_cancelled()
    {
        using var chat = Group;
        var search = new ChatSearch();
        var progress = new List<double>();
        IReadOnlyList<SearchHit>? done = null;
        search.ProgressChanged += (_, p) => progress.Add(p);
        search.Completed += (_, r) => done = r;
        var hits = search.Find(chat, new SearchQuery { Text = "тест" }, Ct);
        Assert.Equal(1.0, progress[^1]);
        Assert.Same(hits, done);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => search.Find(chat, new SearchQuery { Text = "тест" }, cts.Token));
    }

    [Fact]
    public void Statistics_add_up()
    {
        using var chat = Group;
        var s = ChatStats.Of(chat);
        Assert.Equal(chat.Messages.Count(m => !m.IsService), s.Total);
        Assert.Equal(s.Total, s.ByHour.Sum());
        Assert.Equal(s.Total, s.ByWeekday.Sum());
        Assert.Equal(s.Total, s.ByMonth.Sum(x => x.Count));
        Assert.Equal(1, s.MissingFiles);
    }

    [Theory]
    [InlineData("Анна Ветрова", "АВ")]
    [InlineData("Здесь был памятник", "ЗБ")]
    [InlineData("Библиотека шарписта | C#, F#", "БШ")]
    [InlineData("🌟", "?")]
    [InlineData("ира", "И")]
    public void Initials_for_avatars(string name, string expected) => Assert.Equal(expected, new Participant("user1", name).Initials);

    [Fact]
    public void Avatar_color_depends_on_id_not_name()
    {
        var a = new Participant("user1000001", "Анна");
        var b = new Participant("user1000001", "Анна Ветрова");
        Assert.Equal(a.ColorIndex, b.ColorIndex);
        Assert.InRange(new Participant("name:Без id", "Без id").ColorIndex, 0, 6);
    }
}
