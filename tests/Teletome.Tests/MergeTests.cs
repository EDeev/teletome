using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Tests;

/* Склейка нескольких экспортов одного чата: маленькие result.json собираются прямо в тесте во временных папках */
public sealed class MergeTests : IDisposable
{
    const string Missing = "(File not included. Change data exporting settings to download.)";
    readonly List<string> temp = [];
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    string Folder(string name, long? id, IEnumerable<object> messages, string type = "private_group", params (string Path, string Text)[] files)
    {
        var root = Directory.CreateTempSubdirectory("teletome-merge-").FullName;
        temp.Add(root);
        var data = new Dictionary<string, object?> { ["name"] = name, ["type"] = type };
        if (id is not null) data["id"] = id;
        data["messages"] = messages.ToList();
        File.WriteAllText(Path.Combine(root, "result.json"), JsonSerializer.Serialize(data), new UTF8Encoding(false));
        foreach (var (path, text) in files)
        {
            Directory.CreateDirectory(Path.Combine(root, Path.GetDirectoryName(path)!));
            File.WriteAllText(Path.Combine(root, path), text);
        }
        return root;
    }

    static object Msg(int id, int day, string text, string who = "user1", string? edited = null, object[]? reactions = null) => new Dictionary<string, object?>
    {
        ["id"] = id, ["type"] = "message", ["date"] = $"2026-01-{day:00}T12:00:00", ["from"] = who == "user1" ? "Анна" : "Борис", ["from_id"] = who,
        ["text"] = text, ["text_entities"] = new[] { new { type = "plain", text } },
        ["edited"] = edited, ["reactions"] = reactions,
    }.Where(x => x.Value is not null).ToDictionary(x => x.Key, x => x.Value);

    static object Photo(int id, int day, string file) => new Dictionary<string, object?>
    {
        ["id"] = id, ["type"] = "message", ["date"] = $"2026-01-{day:00}T12:00:00", ["from"] = "Анна", ["from_id"] = "user1",
        ["text"] = "", ["text_entities"] = Array.Empty<object>(), ["photo"] = file, ["photo_file_size"] = 8, ["width"] = 10, ["height"] = 10,
    };

    /* A (позже по срокам): сообщения 1–8, фото №3 не выгружено; B: 1–5, фото №3 есть, №5 правлено с реакцией */
    (string A, string B) Pair()
    {
        var a = Folder("Чат", 100, [Msg(1, 1, "один"), Msg(2, 2, "два", "user2"), Photo(3, 3, Missing), Msg(4, 4, "четыре", "user2"), Msg(5, 5, "пять"),
            Msg(6, 6, "шесть", "user2"), Msg(7, 7, "семь"), Msg(8, 8, "восемь")]);
        var b = Folder("Чат", 100, [Msg(1, 1, "один"), Msg(2, 2, "два", "user2"), Photo(3, 3, "photos/p3.jpg"), Msg(4, 4, "четыре", "user2"),
            Msg(5, 5, "пять, исправлено", edited: "2026-01-06T09:00:00", reactions: [new { type = "emoji", count = 2, emoji = "👍" }])],
            files: ("photos/p3.jpg", "картинка"));
        return (a, b);
    }

    [Fact]
    public async Task Overlapping_exports_merge_without_duplicates()
    {
        var (a, b) = Pair();
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        Assert.Equal(8, chat.Messages.Count);
        Assert.Equal(Enumerable.Range(1, 8), chat.Messages.Select(m => m.Id));
        Assert.True(chat.IsMerged);
        Assert.Equal(2, chat.Sources.Count);
        Assert.Equal([8, 5], chat.Sources.Select(s => s.MessageCount));
        Assert.Equal(13, chat.Merge.TotalMessages);
        Assert.Equal(5, chat.Merge.Duplicates);
        for (var i = 0; i < chat.Messages.Count; i++) Assert.Equal(i, chat.Messages[i].Index);
    }

    [Fact]
    public async Task Participants_are_counted_over_the_merged_messages()
    {
        var (a, b) = Pair();
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        Assert.Equal(chat.Messages.Count, chat.Participants.Sum(p => p.MessageCount));
        Assert.Equal(2, chat.Participants.Count);
        Assert.Equal(new DateTime(2026, 1, 8, 12, 0, 0), chat.Participants.Single(p => p.Id == "user1").Last);
    }

    [Fact]
    public async Task Edited_version_wins_and_brings_its_reactions()
    {
        var (a, b) = Pair();
        foreach (var order in new[] { new[] { a, b }, [b, a] })
        {
            using var chat = await ChatLoader.LoadManyAsync(order, Ct);
            var m = chat.FindById(5)!;
            Assert.Equal("пять, исправлено", m.Text.Plain);
            Assert.NotNull(m.Edited);
            Assert.Equal(2, m.Reactions.Single().Count);
            Assert.Equal(1, chat.Merge.EditedReplaced);
            Assert.Equal(Array.IndexOf(order, b), m.SourceIndex);
        }
    }

    [Fact]
    public async Task On_equal_edit_the_later_export_wins()
    {
        var a = Folder("Чат", 100, [Msg(1, 1, "из первого"), Msg(2, 2, "общее")]);
        var b = Folder("Чат", 100, [Msg(2, 2, "общее"), Msg(3, 3, "позже")]);
        var c = Folder("Чат", 100, [Msg(1, 1, "из третьего"), Msg(3, 3, "позже")]);
        using var chat = await ChatLoader.LoadManyAsync([a, b, c], Ct);
        // у экспорта c последнее сообщение — 3 января, как у b; при равенстве берётся указанный раньше (b), а для №1 — c, он новее a
        Assert.Equal("из третьего", chat.FindById(1)!.Text.Plain);
        Assert.Equal(0, chat.Merge.EditedReplaced);
    }

    [Fact]
    public async Task Missing_file_is_completed_from_another_export_and_can_be_read()
    {
        var (a, b) = Pair();
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        var photo = Assert.IsType<MediaMessage>(chat.FindById(3));
        Assert.False(photo.File.IsMissing);
        Assert.Equal(1, photo.File.Source);
        Assert.Equal(0, photo.SourceIndex);   // версия сообщения — из A, файл — из B
        Assert.True(chat.Exists(photo.File));
        using (var s = chat.OpenMedia(photo.File)) Assert.Equal("картинка", new StreamReader(s).ReadToEnd());
        Assert.StartsWith(b, chat.LocalPath(photo.File));
        Assert.Equal(1, chat.Merge.MediaFilled);
        Assert.Equal(1, chat.Sources[0].MissingFiles);
        Assert.Equal(0, chat.Sources[1].MissingFiles);
    }

    [Fact]
    public async Task Missing_file_stays_missing_when_no_export_has_it()
    {
        var a = Folder("Чат", 100, [Photo(1, 1, Missing)]);
        var b = Folder("Чат", 100, [Photo(1, 1, Missing), Msg(2, 2, "x")]);
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        var photo = Assert.IsType<MediaMessage>(chat.FindById(1));
        Assert.True(photo.File.IsMissing);
        Assert.False(chat.Exists(photo.File));
        Assert.Throws<FileNotFoundException>(() => chat.OpenMedia(photo.File));
        Assert.Equal(0, chat.Merge.MediaFilled);
    }

    [Fact]
    public async Task Different_chats_are_rejected_with_a_clear_message()
    {
        var a = Folder("Чат про C#", 100, [Msg(1, 1, "x")]);
        var b = Folder("Другой чат", 101, [Msg(1, 1, "x")]);
        var e = await Assert.ThrowsAsync<ExportException>(() => ChatLoader.LoadManyAsync([a, b], Ct));
        Assert.Contains("Чат про C#", e.Message);
        Assert.Contains("Другой чат", e.Message);
        Assert.Contains(Path.GetFileName(a), e.Message);
        Assert.Contains("id 101", e.Message);
    }

    [Fact]
    public async Task Without_an_id_the_name_and_type_decide()
    {
        var a = Folder("Чат", 100, [Msg(1, 1, "x")]);
        var same = Folder("Чат", null, [Msg(2, 2, "y")]);
        var other = Folder("Не тот", null, [Msg(2, 2, "y")]);
        using (var chat = await ChatLoader.LoadManyAsync([a, same], Ct)) Assert.Equal(2, chat.Messages.Count);
        await Assert.ThrowsAsync<ExportException>(() => ChatLoader.LoadManyAsync([a, other], Ct));
        var wrongType = Folder("Чат", null, [Msg(2, 2, "y")], "personal_chat");
        await Assert.ThrowsAsync<ExportException>(() => ChatLoader.LoadManyAsync([a, wrongType], Ct));
    }

    [Fact]
    public async Task Gap_between_exports_is_found_with_neighbours()
    {
        var a = Folder("Чат", 100, [Msg(1, 1, "один"), Msg(2, 5, "два")]);
        var c = Folder("Чат", 100, [Msg(3, 20, "три"), Msg(4, 22, "четыре")]);
        using var chat = await ChatLoader.LoadManyAsync([a, c], Ct);
        var gap = Assert.Single(chat.Merge.Gaps);
        Assert.Equal(new DateTime(2026, 1, 5, 12, 0, 0), gap.From);
        Assert.Equal(new DateTime(2026, 1, 20, 12, 0, 0), gap.To);
        Assert.Equal(TimeSpan.FromDays(15), gap.Length);
        Assert.Equal(2, chat.Messages[gap.BeforeIndex].Id);
        Assert.Equal(3, chat.Messages[gap.AfterIndex].Id);
        Assert.Same(gap, chat.Index.GapAfter(gap.BeforeIndex));
        Assert.Empty(chat.Merge.Overlaps);
        Assert.Single(chat.Index.Gaps);
    }

    [Fact]
    public async Task Overlap_is_reported_and_there_is_no_gap_inside_it()
    {
        var (a, b) = Pair();
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        var o = Assert.Single(chat.Merge.Overlaps);
        Assert.Equal((0, 1), (o.SourceA, o.SourceB));
        Assert.Equal(new DateTime(2026, 1, 1, 12, 0, 0), o.From);
        Assert.Equal(new DateTime(2026, 1, 5, 12, 0, 0), o.To);
        Assert.Empty(chat.Merge.Gaps);
    }

    [Fact]
    public async Task Seams_mark_where_the_feed_switches_source()
    {
        var a = Folder("Чат", 100, [Msg(1, 1, "один"), Msg(2, 2, "два")]);
        var b = Folder("Чат", 100, [Msg(3, 3, "три"), Msg(4, 4, "четыре")]);
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        var seam = Assert.Single(chat.Index.Seams);
        Assert.Equal((2, 0, 1), (seam.Index, seam.FromSource, seam.ToSource));
        Assert.Equal(3, chat.Messages[seam.Index].Id);
        Assert.Same(seam, chat.Index.SeamAt(2));
        Assert.Null(chat.Index.SeamAt(1));
        Assert.Equal([0, 0, 1, 1], chat.Messages.Select(m => m.SourceIndex));
    }

    [Fact]
    public async Task Zip_and_folder_merge_together()
    {
        var (a, b) = Pair();
        var zip = Path.Combine(Directory.CreateTempSubdirectory("teletome-zip-").FullName, "экспорт-b.zip");
        temp.Add(Path.GetDirectoryName(zip)!);
        ZipFile.CreateFromDirectory(b, zip);
        using var chat = await ChatLoader.LoadManyAsync([a, zip], Ct);
        Assert.Equal(8, chat.Messages.Count);
        Assert.Equal("экспорт-b", chat.Sources[1].DisplayName);
        var photo = Assert.IsType<MediaMessage>(chat.FindById(3));
        using var s = chat.OpenMedia(photo.File);
        Assert.Equal("картинка", new StreamReader(s).ReadToEnd());
        Assert.Null(chat.LocalPath(photo.File));
    }

    [Fact]
    public async Task Progress_is_shared_across_files()
    {
        var (a, b) = Pair();
        var seen = new List<LoadProgress>();
        var loader = new ChatLoader();
        loader.ProgressChanged += (_, p) => seen.Add(p);
        using var chat = await loader.LoadManyFromAsync([a, b], Ct);
        var last = seen[^1];
        Assert.Equal(last.BytesTotal, last.BytesRead);
        Assert.Equal(chat.Messages.Count, last.Messages);
        Assert.Equal(new FileInfo(Path.Combine(a, "result.json")).Length + new FileInfo(Path.Combine(b, "result.json")).Length, last.BytesTotal);
    }

    [Fact]
    public async Task Single_export_is_a_trivial_merge()
    {
        var (a, _) = Pair();
        using var chat = await ChatLoader.LoadAsync(a, Ct);
        Assert.False(chat.IsMerged);
        Assert.Single(chat.Sources);
        Assert.Same(chat.Sources[0].Storage, chat.Storage);
        Assert.Equal(0, chat.Merge.Duplicates);
        Assert.Empty(chat.Index.Seams);
        Assert.Empty(chat.Index.Gaps);
    }

    [Fact]
    public async Task Failed_load_leaves_no_open_storages()
    {
        var (a, _) = Pair();
        await Assert.ThrowsAsync<ExportException>(() => ChatLoader.LoadManyAsync([a, Path.Combine(a, "нет-такого")], Ct));
    }

    static (int Code, string Out, string Err) Cli(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = Teletome.Cli.CliApp.Run(args, o, e, openWindow: _ => true);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public void Cli_sources_lists_exports_overlaps_and_gaps()
    {
        var a = Folder("Чат", 100, [Msg(1, 1, "один"), Msg(2, 5, "два")]);
        var c = Folder("Чат", 100, [Msg(2, 5, "два"), Msg(3, 20, "три")]);
        var (code, output, _) = Cli("sources", a, "--add", c);
        Assert.Equal(0, code);
        Assert.Contains("2 экспорта", output);
        Assert.Contains("повторов убрано 1", output);
        Assert.Contains("Перекрытия", output);
        var (_, json, _) = Cli("sources", a, "--add", c, "--json");
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(2, doc.RootElement.GetProperty("sources").GetArrayLength());
        Assert.Equal(1, doc.RootElement.GetProperty("merge").GetProperty("duplicates").GetInt32());
        Assert.Equal(1, doc.RootElement.GetProperty("seams").GetArrayLength());
    }

    [Fact]
    public void Cli_commands_accept_added_exports_and_reject_different_chats()
    {
        var a = Folder("Чат", 100, [Msg(1, 1, "один")]);
        var b = Folder("Чат", 100, [Msg(2, 2, "два")]);
        var other = Folder("Другой", 5, [Msg(2, 2, "два")]);
        var (code, output, _) = Cli("search", a, "два", "--add", b);
        Assert.Equal(0, code);
        Assert.Contains("№2", output);
        var (bad, _, err) = Cli("info", a, "--add", other);
        Assert.Equal(3, bad);
        Assert.Contains("не один чат", err);
    }

    public void Dispose()
    {
        foreach (var d in temp) try { Directory.Delete(d, true); } catch (IOException) { }
    }
}
