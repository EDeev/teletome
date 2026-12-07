using Teletome.Core;

namespace Teletome.Tests;

public sealed class SessionTests
{
    static string Temp() => Directory.CreateTempSubdirectory("teletome-session-").FullName;

    [Fact]
    public void Session_round_trips_with_search_bookmarks_and_place()
    {
        var dir = Temp();
        try
        {
            var file = Path.Combine(dir, "чат" + Session.Extension);
            var s = new Session
            {
                Paths = ["/a/ChatExport_1", "/b/Курсовой.zip"], ChatId = 42, ChatName = "Курсовой", AnchorMessageId = 120, MeId = "user1",
                Search = new SessionSearch("пятниц", false, "user2", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), "photo"),
                InfoTab = 3, StatsOpen = true, Bookmarks = [new Bookmark(5, "важное"), new Bookmark(7)],
            };
            SessionFile.Save(file, s);
            var back = SessionFile.Load(file);
            Assert.Equal(s.Paths, back.Paths);
            Assert.Equal(120, back.AnchorMessageId);
            Assert.Equal("user1", back.MeId);
            Assert.Equal(s.Search, back.Search);
            Assert.Equal("photo", back.Search!.Kind);   // вид сообщений из кнопок под строкой поиска
            Assert.Equal(3, back.InfoTab);
            Assert.True(back.StatsOpen);
            Assert.Equal([5, 7], back.Bookmarks.Select(b => b.MessageId));
            Assert.Equal("важное", back.Bookmarks[0].Note);
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Old_session_without_search_kind_loads_with_any_kind()
    {
        var dir = Temp();
        try
        {
            var file = Path.Combine(dir, "старая" + Session.Extension);
            File.WriteAllText(file, """{"format":1,"app":"Teletome","paths":["/a"],"search":{"text":"отчёт","regex":false}}""");
            Assert.Null(SessionFile.Load(file).Search!.Kind);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("не json")]
    [InlineData("""{"app":"Другое","paths":["/x"]}""")]
    [InlineData("""{"app":"Teletome","paths":[]}""")]
    [InlineData("""{"app":"Teletome","format":99,"paths":["/x"]}""")]
    [InlineData("null")]
    public void Broken_foreign_empty_or_newer_session_is_a_clear_error(string json)
    {
        using var s = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
        Assert.Throws<SessionException>(() => SessionFile.Read(s));
    }

    [Fact]
    public void Relative_paths_are_resolved_from_the_session_folder_and_bookmarks_are_cleaned()
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            """{"app":"Teletome","paths":["экспорт","/abs/path"],"infoTab":99,"bookmarks":[{"messageId":3},{"messageId":3},{"messageId":-1}]}"""));
        var s = SessionFile.Read(stream);
        Assert.Equal(0, s.InfoTab);
        Assert.Equal([3], s.Bookmarks.Select(b => b.MessageId));
        var resolved = SessionFile.Resolve(s, "/home/u/сессии/чат.teletome");
        Assert.Equal(Path.GetFullPath("/home/u/сессии/экспорт"), resolved[0]);
        Assert.Equal("/abs/path", resolved[1]);
    }

    [Fact]
    public void Missing_session_file_is_a_session_error()
    {
        Assert.Throws<SessionException>(() => SessionFile.Load("/нет/такого/файла.teletome"));
    }
}
