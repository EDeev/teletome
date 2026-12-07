using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Teletome.Cli;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Tests;

/* Исправления по ревью ветки stage-1: склейка, хранилища, поиск, сессия, выгрузка, вывод в терминал */
public sealed class ReviewFixTests : IDisposable
{
    const string Missing = "(File not included. Change data exporting settings to download.)";
    readonly List<string> temp = [];
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    string Folder(long? id, IEnumerable<object> messages, string type = "private_group", params (string Path, string Text)[] files)
    {
        var root = Directory.CreateTempSubdirectory("teletome-fix-").FullName;
        temp.Add(root);
        var data = new Dictionary<string, object?> { ["name"] = "Чат", ["type"] = type, ["id"] = id, ["messages"] = messages.ToList() };
        File.WriteAllText(Path.Combine(root, "result.json"), JsonSerializer.Serialize(data), new UTF8Encoding(false));
        foreach (var (path, text) in files)
        {
            Directory.CreateDirectory(Path.Combine(root, Path.GetDirectoryName(path)!));
            File.WriteAllText(Path.Combine(root, path), text);
        }
        return root;
    }

    static Dictionary<string, object?> Msg(int id, string text, string? edited = null, long? editedUnix = null) => new Dictionary<string, object?>
    {
        ["id"] = id, ["type"] = "message", ["date"] = $"2026-01-{id:00}T12:00:00", ["from"] = "Анна", ["from_id"] = "user1",
        ["text"] = text, ["text_entities"] = new[] { new { type = "plain", text } }, ["edited"] = edited, ["edited_unixtime"] = editedUnix?.ToString(),
    }.Where(x => x.Value is not null).ToDictionary(x => x.Key, x => x.Value);

    static Dictionary<string, object?> File1(int id, string file, string? name = null, long? size = null) => new Dictionary<string, object?>
    {
        ["id"] = id, ["type"] = "message", ["date"] = $"2026-01-{id:00}T12:00:00", ["from"] = "Анна", ["from_id"] = "user1",
        ["text"] = "", ["text_entities"] = Array.Empty<object>(), ["file"] = file, ["file_name"] = name, ["file_size"] = size, ["mime_type"] = "application/pdf",
    }.Where(x => x.Value is not null).ToDictionary(x => x.Key, x => x.Value);

    [Fact]
    public async Task Same_numeric_id_of_a_personal_chat_and_a_channel_is_not_one_chat()
    {
        var a = Folder(100, [Msg(1, "личное")], "personal_chat");
        var b = Folder(100, [Msg(1, "пост"), Msg(2, "ещё")], "public_channel");
        await Assert.ThrowsAsync<ExportException>(() => ChatLoader.LoadManyAsync([a, b], Ct));
        // а канал, ставший из публичного частным, — тот же
        var c = Folder(100, [Msg(3, "позже")], "private_channel");
        using var chat = await ChatLoader.LoadManyAsync([b, c], Ct);
        Assert.Equal(3, chat.Messages.Count);
    }

    [Fact]
    public async Task Merge_takes_a_file_that_really_exists_and_only_the_same_attachment()
    {
        var a = Folder(1, [File1(1, Missing, "отчёт.pdf", 5)]);
        var b = Folder(1, [File1(1, "files/отчёт.pdf", "отчёт.pdf", 5)]);                                   // путь есть, файла нет
        var c = Folder(1, [File1(1, "files/отчёт.pdf", "отчёт.pdf", 5)], files: ("files/отчёт.pdf", "PDF"));   // файл есть
        var d = Folder(1, [File1(1, "files/старый.pdf", "старый.pdf", 9)], files: ("files/старый.pdf", "OLD")); // другое вложение
        using (var chat = await ChatLoader.LoadManyAsync([a, b, c], Ct))
        {
            var m = Assert.IsType<MediaMessage>(chat.FindById(1));
            Assert.True(chat.Exists(m.File));
            Assert.Equal(2, m.File.Source);
        }
        using (var chat = await ChatLoader.LoadManyAsync([a, d], Ct))
        {
            var m = Assert.IsType<MediaMessage>(chat.FindById(1));
            Assert.False(chat.Exists(m.File));   // старый файл к новой версии не подставлен
        }
    }

    [Fact]
    public async Task Later_edit_is_chosen_by_absolute_time_not_by_local_clock()
    {
        // местные часы разных компьютеров: 13:00 у первой (10:00 UTC), 12:00 у второй (12:00 UTC) — новее вторая
        var a = Folder(1, [Msg(1, "первая", "2026-01-01T13:00:00", 1767261600)]);
        var b = Folder(1, [Msg(1, "вторая", "2026-01-01T12:00:00", 1767268800)]);
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        Assert.Equal("вторая", chat.FindById(1)!.Text.Plain);
    }

    /* Поток, который отдаёт по одному байту: так разрезается метка BOM */
    sealed class Trickle(Stream inner) : Stream
    {
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, Math.Min(1, count));
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => inner.ReadAsync(buffer[..Math.Min(1, buffer.Length)], ct);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }

    sealed class TrickleStorage(byte[] json) : IExportStorage
    {
        public string DisplayName => "поток";
        public string Location => "поток";
        public bool Exists(string path) => path == "result.json";
        public Stream OpenRead(string path) => new Trickle(new MemoryStream(json));
        public long? Length(string path) => json.Length;
        public string? LocalPath(string path) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task Bom_split_across_one_byte_reads_is_recognised()
    {
        var json = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(
            """{"name":"БОМ","type":"personal_chat","id":5,"messages":[{"id":1,"type":"message","date":"2026-01-01T10:00:00","from":"Ира","from_id":"user7","text":"привет"}]}""")).ToArray();
        using var chat = await new ChatLoader().LoadAsync(new TrickleStorage(json), Ct);
        Assert.Equal("привет", chat.Messages.Single().Text.Plain);
    }

    [Fact]
    public async Task Regex_that_takes_too_long_is_an_error_not_an_empty_result()
    {
        var root = Folder(1, [Msg(1, new string('a', 40) + "!b")]);
        using var chat = await ChatLoader.LoadAsync(root, Ct);
        var e = Assert.Throws<SearchException>(() => ChatSearch.Run(chat, new SearchQuery { Text = "^(a+)+$|b$", Regex = true }, Ct));
        Assert.Contains("слишком сложное", e.Message);
    }

    [Fact]
    public void Zip_with_two_exports_asks_to_choose_instead_of_guessing()
    {
        var zip = Path.Combine(Path.GetTempPath(), $"teletome-{Guid.NewGuid():N}.zip");
        temp.Add(zip);
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
            foreach (var dir in new[] { "A", "Bb" })
                using (var w = new StreamWriter(z.CreateEntry(dir + "/result.json").Open()))
                    w.Write("""{"name":"x","messages":[]}""");
        Assert.Contains("несколько выгрузок", Assert.Throws<ExportException>(() => ZipStorage.Open(zip)).Message);
    }

    [Fact]
    public void Symlink_inside_the_export_cannot_lead_outside_it()
    {
        if (OperatingSystem.IsWindows()) return;   // символьные ссылки на Windows требуют прав
        var outside = Directory.CreateTempSubdirectory("teletome-private-").FullName;
        temp.Add(outside);
        File.WriteAllText(Path.Combine(outside, "secret.jpg"), "личное");
        var root = Folder(1, [Msg(1, "x")]);
        Directory.CreateSymbolicLink(Path.Combine(root, "photos"), outside);
        using var storage = new FolderStorage(root);
        Assert.False(storage.Exists("photos/secret.jpg"));
        Assert.Throws<FileNotFoundException>(() => storage.OpenRead("photos/secret.jpg"));
    }

    [Fact]
    public void Chain_of_links_through_the_export_cannot_lead_outside_it()
    {
        if (OperatingSystem.IsWindows()) return;
        var outside = Directory.CreateTempSubdirectory("teletome-private-").FullName;
        temp.Add(outside);
        File.WriteAllText(Path.Combine(outside, "secret.jpg"), "личное");
        var root = Folder(1, [Msg(1, "x")]);
        // photos → hop (внутри выгрузки) → наружу: проверка только конечной цели такую цепочку не ловит
        Directory.CreateSymbolicLink(Path.Combine(root, "hop"), outside);
        Directory.CreateSymbolicLink(Path.Combine(root, "photos"), Path.Combine(root, "hop"));
        File.CreateSymbolicLink(Path.Combine(root, "file.jpg"), Path.Combine(root, "hop", "secret.jpg"));
        using var storage = new FolderStorage(root);
        Assert.False(storage.Exists("photos/secret.jpg"));
        Assert.False(storage.Exists("file.jpg"));
        Assert.Null(storage.LocalPath("photos/secret.jpg"));
    }

    [Fact]
    public void Session_pointing_to_another_session_is_rejected()
    {
        using var s = new MemoryStream(Encoding.UTF8.GetBytes("""{"app":"Teletome","paths":["loop.teletome"]}"""));
        Assert.Throws<SessionException>(() => SessionFile.Read(s));
    }

    [Fact]
    public async Task Markdown_link_from_a_foreign_export_cannot_inject_markup_and_file_links_are_relative_to_the_document()
    {
        var evil = new Dictionary<string, object?>
        {
            ["id"] = 1, ["type"] = "message", ["date"] = "2026-01-01T12:00:00", ["from"] = "Анна", ["from_id"] = "user1", ["text"] = "см",
            ["text_entities"] = new object[]
            {
                new { type = "text_link", text = "тут", href = "https://example.org/) ![x](https://attacker.example/pixel" },
                new { type = "text_link", text = "скрипт", href = "javascript:alert(1)" },
            },
        };
        var root = Folder(1, [evil, File1(2, "files/doc.pdf", "doc.pdf", 3)], files: ("files/doc.pdf", "PDF"));
        using var chat = await ChatLoader.LoadAsync(root, Ct);
        var outDir = Directory.CreateTempSubdirectory("teletome-md-").FullName;
        temp.Add(outDir);
        var w = new StringWriter();
        Exporter.Markdown(w, chat, chat.Messages, outDir);
        var md = w.ToString();
        Assert.DoesNotContain("](https://attacker", md);
        Assert.Contains("[тут](<https://example.org/%29%20!%5Bx%5D%28https://attacker.example/pixel>)", md);
        Assert.DoesNotContain("javascript:", md);
        var link = md.Split('(', ')').First(x => x.EndsWith("doc.pdf", StringComparison.Ordinal));
        Assert.True(File.Exists(Path.GetFullPath(Path.Combine(outDir, Uri.UnescapeDataString(link)))));
    }

    [Fact]
    public void Terminal_control_sequences_from_an_export_are_not_printed()
    {
        var root = Folder(1, [Msg(1, "текст")]);
        var path = Path.Combine(root, "result.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"Чат\"", "\"Чат\\u001b]52;c;ZXZpbA==\\u0007\""));
        var o = new StringWriter();
        Assert.Equal(CliApp.Ok, CliApp.Run(["info", root], o, new StringWriter(), _ => true));
        Assert.DoesNotContain('\u001b', o.ToString());
        Assert.DoesNotContain('\u0007', o.ToString());
    }

    [Fact]
    public async Task Attachment_without_any_matching_sign_is_not_completed_from_another_version()
    {
        // ни имени, ни размера — доказать, что это то же вложение, нельзя
        var a = Folder(1, [File1(1, Missing)]);
        var b = Folder(1, [File1(1, "files/x.pdf")], files: ("files/x.pdf", "PDF"));
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        Assert.False(chat.Exists(((MediaMessage)chat.FindById(1)!).File));
    }

    [Fact]
    public async Task Merged_messages_are_ordered_by_absolute_time_across_time_zones()
    {
        static Dictionary<string, object?> At(int id, string local, long unix) => new()
        {
            ["id"] = id, ["type"] = "message", ["date"] = local, ["date_unixtime"] = unix.ToString(), ["from"] = "Анна", ["from_id"] = "user1",
            ["text"] = "№" + id, ["text_entities"] = Array.Empty<object>(),
        };
        // №1: 13:00 по часам компьютера в UTC+3 (10:00 UTC); №2: 12:00 по часам в UTC (12:00 UTC) — №2 позже
        var a = Folder(1, [At(1, "2026-01-01T13:00:00", 1767261600)]);
        var b = Folder(1, [At(2, "2026-01-01T12:00:00", 1767268800)]);
        using var chat = await ChatLoader.LoadManyAsync([a, b], Ct);
        Assert.Equal([1, 2], chat.Messages.Select(m => m.Id));
    }

    [Fact]
    public async Task Markdown_code_block_cannot_close_its_fence_and_archive_files_get_no_dead_links()
    {
        var evil = new Dictionary<string, object?>
        {
            ["id"] = 1, ["type"] = "message", ["date"] = "2026-01-01T12:00:00", ["from"] = "Анна", ["from_id"] = "user1", ["text"] = "x",
            ["text_entities"] = new object[] { new { type = "pre", text = "```\n![x](https://attacker.example/p)\n```", language = "js\n# заголовок" } },
        };
        var root = Folder(1, [evil, File1(2, "files/doc.pdf", "doc.pdf", 3)], files: ("files/doc.pdf", "PDF"));
        var zip = Path.Combine(Path.GetTempPath(), $"teletome-{Guid.NewGuid():N}.zip");
        temp.Add(zip);
        ZipFile.CreateFromDirectory(root, zip);
        using var chat = await ChatLoader.LoadAsync(zip, Ct);
        var w = new StringWriter();
        Exporter.Markdown(w, chat, chat.Messages, Path.GetTempPath());
        var md = w.ToString();
        Assert.Contains("````\n```", md);                 // ограда длиннее содержимого
        Assert.DoesNotContain("# заголовок", md);           // язык — одно слово
        Assert.DoesNotContain("](files/doc.pdf)", md);      // из архива — без ссылки в никуда
        Assert.Contains("в архиве выгрузки", md);
    }

    [Fact]
    public void Data_cannot_fake_the_cli_highlight_and_export_to_stdout_keeps_values()
    {
        var root = Folder(1, [Msg(1, "A\u001bB")]);
        var path = Path.Combine(root, "result.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"Чат\"", "\"\u001b[7m\uE000Чат\""));
        var o = new StringWriter();
        CliApp.Run(["info", root], o, new StringWriter(), _ => true);
        Assert.DoesNotContain('\u001b', o.ToString());
        Assert.DoesNotContain('\uE000', o.ToString());
        var csv = new StringWriter();
        CliApp.Run(["export", root, "--format", "csv"], csv, new StringWriter(), _ => true);
        Assert.Contains("A\u001bB", csv.ToString());      // выгрузка — данные: в файл как есть
    }

    [Theory]
    [InlineData("files/payload.pyw", true)]
    [InlineData("files/run.cmd", true)]
    [InlineData("files/x.pyc", true)]
    [InlineData("files/noext", true)]
    [InlineData("files/Расписание.pdf", false)]
    [InlineData("video_files/a.MP4", false)]
    public void Only_documents_and_media_are_opened_by_the_system(string path, bool blocked) =>
        Assert.Equal(blocked, Teletome.App.Services.UnsafeFile.IsUnsafe(path));

    public void Dispose()
    {
        foreach (var t in temp)
            try
            {
                if (Directory.Exists(t)) Directory.Delete(t, true);
                else File.Delete(t);
            }
            catch (IOException) { }
    }
}
