using System.Text.Json;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Tests;

/* Список чатов с папками, избранное и копии чатов: дерево, файл библиотеки, два окна сразу, порча файла */
public sealed class LibraryTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("teletome-lib-").FullName;
    static CancellationToken Ct => TestContext.Current.CancellationToken;
    public void Dispose() => Directory.Delete(root, true);

    static ChatEntry Chat(string key) => new() { Key = key, Name = key.ToUpperInvariant(), Paths = ["/x/" + key], Opened = new DateTime(2026, 12, 16) };
    static string Show(Library l)
    {
        static string One(LibraryNode n) => (n.Pinned ? "^" : "") + (n.Chat?.Key ?? $"{n.Folder}[{string.Join(" ", n.Children.Select(One))}]");
        return string.Join(" ", l.Nodes.Select(One));
    }

    static Library Sample()
    {
        var l = new Library();
        foreach (var k in new[] { "d", "c", "b", "a" }) l.AddChat(Chat(k));
        var study = l.AddFolder("Учёба", 0);
        l.AddFolder("Вуз", 1, study.Id);
        return l;       // Учёба[Вуз[]] a b c d
    }

    static string Id(Library l, string name) => l.Find(n => n.Chat?.Key == name || n.Folder == name)!.Node.Id;

    [Fact]
    public void Chats_and_folders_move_anywhere_but_not_into_themselves()
    {
        var l = Sample();
        Assert.Equal("Учёба[Вуз[]] a b c d", Show(l));
        Assert.True(l.Move(Id(l, "b"), Id(l, "Вуз"), DropPlace.Into));
        Assert.True(l.Move(Id(l, "d"), Id(l, "a"), DropPlace.Before));
        Assert.True(l.Move(Id(l, "Учёба"), Id(l, "c"), DropPlace.After));
        Assert.Equal("d a c Учёба[Вуз[b]]", Show(l));
        Assert.False(l.Move(Id(l, "Учёба"), Id(l, "Вуз"), DropPlace.Into));      // папка внутрь своей же папки
        Assert.False(l.Move(Id(l, "Учёба"), Id(l, "Учёба"), DropPlace.Into));
        Assert.True(l.Move(Id(l, "b"), null, DropPlace.Into));                   // наружу
        Assert.Equal("d a c Учёба[Вуз[]] b", Show(l));
        Assert.Equal(0, l.Find(n => n.Folder == "Учёба")!.Node.ChatCount);
        l.Move(Id(l, "a"), Id(l, "Вуз"), DropPlace.Into);
        l.Unfold(Id(l, "Учёба"));                                               // папку удалили - содержимое осталось
        Assert.Equal("d c Вуз[a] b", Show(l));
    }

    [Fact]
    public void Pinned_stay_on_top()
    {
        var l = Sample();
        l.Pin(Id(l, "c"), true);
        Assert.Equal("^c Учёба[Вуз[]] a b d", Show(l));
        l.AddChat(Chat("new"));
        Assert.Equal("^c new Учёба[Вуз[]] a b d", Show(l));
        l.Move(Id(l, "d"), Id(l, "c"), DropPlace.Before);                        // поставили к закреплённым - закрепился
        Assert.Equal("^d ^c new Учёба[Вуз[]] a b", Show(l));
        l.Move(Id(l, "d"), Id(l, "Учёба"), DropPlace.Into);
        Assert.Equal("^c new Учёба[Вуз[] d] a b", Show(l));
        l.Pin(Id(l, "c"), false);
        Assert.Equal("c new Учёба[Вуз[] d] a b", Show(l));
    }

    [Fact]
    public void Library_survives_restart_and_two_windows()
    {
        var one = new LibraryStore(root);
        Assert.Equal("a b", Show(one.Load(() => { var l = new Library(); l.AddChat(Chat("b")); l.AddChat(Chat("a")); return l; })));
        var two = new LibraryStore(root);
        two.Load();
        one.Update(l => { l.AddFolder("Первое окно", 2).Expanded = false; });
        two.Update(l => l.AddFolder("Второе окно", 3));
        one.Update(l => l.Favorites.Add(new Favorite { ChatKey = "a", ChatName = "А", MessageId = 7, Text = [new TextSpan(SpanKind.Bold, "Важно"), new TextSpan(SpanKind.TextLink, "тут", "https://example.org")], Added = DateTime.Now }));
        Assert.True(two.Refresh());
        Assert.False(two.Refresh());
        Assert.Equal("Второе окно[] Первое окно[] a b", Show(two.Current));
        Assert.False(two.Current.Find(n => n.Folder == "Первое окно")!.Node.Expanded);
        var f = Assert.Single(two.Current.Favorites);
        Assert.Equal("Важнотут", f.Plain);
        Assert.Equal("https://example.org", f.Text[1].Target);
        Assert.Equal("Второе окно[] Первое окно[] a b", Show(new LibraryStore(root).Load(() => throw new InvalidOperationException("файл уже есть"))));
    }

    [Fact]
    public async Task Parallel_changes_are_not_lost()
    {
        new LibraryStore(root).Load(() => { var l = new Library(); l.AddChat(Chat("a")); return l; });
        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            var s = new LibraryStore(root);
            s.Load();
            for (var k = 0; k < 10; k++) s.Update(l => l.AddChat(Chat($"w{i}-{k}")));
        }, Ct)));
        Assert.Equal(81, new LibraryStore(root).Load().Chats.Count());
    }

    [Fact]
    public void Broken_file_is_set_aside_and_a_newer_one_is_not_overwritten()
    {
        var file = Path.Combine(root, "library.json");
        File.WriteAllText(file, "{ \"Nodes\": [ {");
        var s = new LibraryStore(root);
        s.Load();
        Assert.Contains("повреждён", s.Problem);
        Assert.Single(Directory.GetFiles(root, "library-повреждён-*.json"));
        var newer = """{ "Format": 99, "Nodes": [], "Favorites": [], "Новое": 1 }""";
        File.WriteAllText(file, newer);
        s = new LibraryStore(root);
        s.Load();
        Assert.Contains("более новой", s.Problem);
        s.Update(l => l.AddChat(Chat("a")));
        Assert.Single(s.Current.Nodes);
        Assert.Equal(newer, File.ReadAllText(file));
    }

    [Fact]
    public void Hand_edited_file_is_repaired()
    {
        var l = Sample();
        l.Nodes.Add(new LibraryNode { Id = l.Nodes[0].Id, Chat = Chat("e") });        // номер уже занят
        l.Nodes.Add(new LibraryNode { Chat = Chat("a") });                             // чат второй раз
        l.Nodes.Add(new LibraryNode());                                                // ни чат, ни папка
        l.Nodes[0].Children[0].Pinned = true;
        File.WriteAllText(Path.Combine(root, "library.json"), JsonSerializer.Serialize(l));
        var read = new LibraryStore(root).Load();
        Assert.Equal("Учёба[Вуз[]] a b c d e", Show(read));
        Assert.Equal(7, read.All().Select(x => x.Node.Id).Distinct().Count());
    }

    [Fact]
    public void File_broken_or_replaced_while_the_window_is_open_is_not_lost()
    {
        var file = Path.Combine(root, "library.json");
        var s = new LibraryStore(root);
        s.Load();
        s.Update(l => l.AddChat(Chat("a")));
        Assert.Null(s.TakeProblem());
        File.WriteAllText(file, "{ \"Nodes\": [ { обрыв");
        s.Update(l => l.AddChat(Chat("b")));                          // своё в памяти целое: записываем его, а испорченный файл откладываем
        Assert.Contains("повреждён", s.TakeProblem());
        Assert.Null(s.TakeProblem());
        Assert.Contains("обрыв", File.ReadAllText(Directory.GetFiles(root, "library-повреждён-*.json").Single()));
        Assert.Equal("b a", Show(new LibraryStore(root).Load()));
        // более новая версия записала файл, который эта не разберёт целиком
        var newer = """{ "Format": 99, "Nodes": "теперь иначе" }""";
        File.WriteAllText(file, newer);
        s.Update(l => l.AddChat(Chat("c")));
        Assert.Contains("более новой", s.TakeProblem());
        s.Update(l => l.AddChat(Chat("d")));
        Assert.Equal(newer, File.ReadAllText(file));
        Assert.Equal("d c", Show(s.Current));
    }

    [Theory]
    [InlineData("null", true)]
    [InlineData("\"1\"", true)]
    [InlineData("1.5", true)]
    [InlineData("99", false)]
    public void Format_number_decides_before_the_rest_is_read(string format, bool broken)
    {
        // поле глубже, чем эта версия умеет разбирать
        var text = $"{{ \"Format\": {format}, \"Новое\": {new string('[', 1000)}{new string(']', 1000)} }}";
        var file = Path.Combine(root, "library.json");
        File.WriteAllText(file, text);
        var s = new LibraryStore(root);
        s.Load();
        Assert.Contains(broken ? "повреждён" : "более новой", s.TakeProblem());
        Assert.Equal(broken, s.Update(l => l.AddChat(Chat("a"))));
        Assert.Equal(broken ? 1 : 0, Directory.GetFiles(root, "library-повреждён-*.json").Length);
        if (!broken) Assert.Equal(text, File.ReadAllText(file));
    }

    [Fact]
    public void File_saved_by_notepad_is_read()
    {
        File.WriteAllText(Path.Combine(root, "library.json"), JsonSerializer.Serialize(Sample()), new System.Text.UTF8Encoding(true));
        Assert.Equal("Учёба[Вуз[]] a b c d", Show(new LibraryStore(root).Load()));
    }

    [Fact]
    public void Copies_are_removed_all_or_none_and_can_be_put_back()
    {
        var dir = Export(("files/план.pdf", "PDF"));
        var saved = new ArchiveCache(Path.Combine(root, "saved"));
        UnpackedArchive x, y;
        using (var from = ChatLoader.OpenStorage(dir)) (x, y) = (saved.Save(from, null, Ct), saved.Save(from, null, Ct));
        using (new UnpackedStorage(y, null)) Assert.Throws<ExportException>(() => ArchiveCache.Removal.Begin([x, y]));      // вторая открыта
        Assert.Equal(2, saved.Entries().Count);
        var r = ArchiveCache.Removal.Begin([x, y]);
        Assert.Empty(saved.Entries());
        using (var from = ChatLoader.OpenStorage(dir)) saved.Remove(saved.Save(from, null, Ct));      // уборка при новом сохранении не трогает изъятое
        r.Undo();
        Assert.Equal(2, saved.Entries().Count);
        ArchiveCache.Removal.Begin([x, y]).Finish();
        Assert.Empty(Directory.GetDirectories(saved.Root));
    }

    [Fact]
    public void Folders_nest_up_to_the_limit_and_nothing_is_dropped_below_it()
    {
        var l = new Library();
        string? parent = null;
        for (var i = 0; i <= Library.MaxDepth; i++) parent = l.AddFolder("п" + i, 0, parent).Id;
        Assert.Equal(Library.MaxDepth, l.All().Max(x => x.Depth));
        l.AddFolder("ещё", 0, parent);                                 // глубже нельзя: встаёт в корень
        Assert.Equal(0, l.All().Single(x => x.Node.Folder == "ещё").Depth);
        l.AddChat(Chat("a"));
        Assert.True(l.IsTooDeep(Id(l, "a"), parent!, DropPlace.Into));
        Assert.False(l.Move(Id(l, "a"), parent, DropPlace.Into));
        Assert.True(l.Move(Id(l, "a"), parent, DropPlace.After));
        // поправили руками или записали иначе: лишняя глубина поднимается, а не выбрасывается
        var deep = new LibraryNode { Chat = Chat("глубоко") };
        for (var i = 0; i < 40; i++) deep = new LibraryNode { Folder = "ф" + i, Children = [deep, new LibraryNode { Chat = Chat("ч" + i) }] };
        l.Nodes.Add(deep);
        File.WriteAllText(Path.Combine(root, "library.json"), JsonSerializer.Serialize(l, new JsonSerializerOptions { MaxDepth = 256 }));
        var s = new LibraryStore(root);
        var read = s.Load();
        Assert.Null(s.Problem);
        Assert.Equal(42, read.Chats.Count());
        Assert.Equal(Library.MaxDepth, read.All().Max(x => x.Depth));
        s.Update(_ => { });
        Assert.Equal(42, new LibraryStore(root).Load().Chats.Count());
    }

    [Fact]
    public void Pinned_chat_dropped_to_the_end_is_unpinned()
    {
        var l = Sample();
        l.Pin(Id(l, "c"), true);
        l.Move(Id(l, "c"), null, DropPlace.Into);
        Assert.Equal("Учёба[Вуз[]] a b d c", Show(l));
    }

    [Fact]
    public void Removed_favorite_keeps_its_files_for_a_day()
    {
        var s = new LibraryStore(root);
        s.Load();
        var f = new Favorite { ChatKey = "a", ChatName = "А", MessageId = 1, ChatLook = new Look(Image: "вид.png") };
        var dir = Directory.CreateDirectory(Path.Combine(s.FilesPath, "favorites", f.Id)).FullName;
        var look = Path.Combine(Directory.CreateDirectory(Path.Combine(s.FilesPath, "looks")).FullName, "вид.png");
        File.WriteAllText(look, "");
        var old = DateTime.UtcNow.AddDays(-30);
        void Age() { Directory.SetLastWriteTimeUtc(dir, old); File.SetLastWriteTimeUtc(look, old); }
        s.Update(l => l.Favorites.Add(f));
        Age();
        FavoriteFiles.Sweep(s.Current, s.FilesPath);
        Assert.True(Directory.Exists(dir) && File.Exists(look));      // нужны, хоть и старые
        s.Update(l => l.Favorites.Clear());
        FavoriteFiles.Sweep(new LibraryStore(root).Load(), s.FilesPath);      // запустили второе окно, а в первом ещё можно «Вернуть»
        Assert.True(Directory.Exists(dir) && File.Exists(look));
        Age();
        FavoriteFiles.Sweep(s.Current, s.FilesPath);
        Assert.False(Directory.Exists(dir) || File.Exists(look));
    }

    [Fact]
    public async Task Library_is_readable_only_by_its_owner()
    {
        if (OperatingSystem.IsWindows()) return;
        var home = Path.Combine(root, "настройки");
        var s = new LibraryStore(home);
        s.Load();
        using var chat = await ChatLoader.LoadAsync(Export(("files/план.pdf", "PDF"), ("files/план_thumb.jpg", "JPG")), Ct);
        var f = FavoriteFiles.Create(chat, chat.Messages[0], s.FilesPath);
        s.Update(l => l.Favorites.Add(f));
        const UnixFileMode Others = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
        Assert.Equal(UnixFileMode.None, File.GetUnixFileMode(s.FilePath) & Others);
        foreach (var path in Directory.GetFileSystemEntries(s.FilesPath, "*", SearchOption.AllDirectories).Append(s.FilesPath).Append(home))
            Assert.True((File.GetUnixFileMode(path) & Others) == 0, path);
    }

    [Fact]
    public async Task Favorite_keeps_poll_place_and_spoiler()
    {
        var dir = Path.Combine(root, "разное");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "result.json"), """
            { "name": "Чат", "type": "private_group", "id": 9, "messages": [
              { "id": 1, "type": "message", "date": "2026-01-01T10:00:00", "from": "Анна", "from_id": "user1", "text": "", "poll": { "question": "Когда?", "closed": false, "total_voters": 3, "answers": [ { "text": "Завтра", "voters": 2, "chosen": true }, { "text": "Потом", "voters": 1, "chosen": false } ] } },
              { "id": 2, "type": "message", "date": "2026-01-01T10:01:00", "from": "Анна", "from_id": "user1", "text": "", "location_information": { "latitude": 55.75, "longitude": 37.61 }, "place_name": "Красная площадь", "address": "Москва" },
              { "id": 3, "type": "message", "date": "2026-01-01T10:02:00", "from": "Анна", "from_id": "user1", "text": "", "photo": "p.jpg", "media_spoiler": true } ] }
            """);
        var s = new LibraryStore(root);
        s.Load();
        using (var chat = await ChatLoader.LoadAsync(dir, Ct)) s.Update(l => l.Favorites.AddRange(chat.Messages.Select(m => FavoriteFiles.Create(chat, m, s.FilesPath))));
        var f = new LibraryStore(root).Load().Favorites;
        Assert.Equal([("Завтра", 2, true), ("Потом", 1, false)], f[0].Media!.Poll!.Answers.Select(a => (a.Text, a.Voters, a.Chosen)));
        Assert.Equal("Красная площадь", f[1].Media!.Title);
        Assert.Equal("Москва · 55.75, 37.61", f[1].Media!.Note);
        Assert.Contains("mlat=55.75", f[1].Media!.Link);
        Assert.True(f[2].Media!.Spoiler);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Favorite_copies_files_up_to_the_limit(long over, bool copied)
    {
        var dir = Export(("files/план.pdf", ""));
        using (var big = new FileStream(Path.Combine(dir, "files", "план.pdf"), FileMode.Open)) big.SetLength(FavoriteFiles.Limit + over);
        using var chat = await ChatLoader.LoadAsync(dir, Ct);
        var f = FavoriteFiles.Create(chat, chat.Messages[0], Path.Combine(root, "library"));
        Assert.Equal(copied, f.Media!.File is not null);
        Assert.Equal(copied, f.Media.Missing is null);
    }

    [Fact]
    public void Original_is_told_by_content_and_a_saved_copy_is_not_swept_as_temporary()
    {
        var dir = Export(("files/план.pdf", "PDF"));
        var saved = new ArchiveCache(Path.Combine(root, "saved"));
        UnpackedArchive copy;
        using (var from = ChatLoader.OpenStorage(dir)) copy = saved.Save(from, null, Ct);
        Assert.True(ArchiveCache.HasOriginal(copy));
        var json = Path.Combine(dir, "result.json");
        var was = File.ReadAllText(json);
        File.WriteAllText(json, was.Replace("чужое", "чужие"));             // по тому же пути легла другая выгрузка того же размера
        Assert.False(ArchiveCache.HasOriginal(copy));
        File.WriteAllText(json, was);
        Assert.True(ArchiveCache.HasOriginal(copy));
        File.Delete(Path.Combine(dir, "files", "план.pdf"));                // сообщения на месте, а вложение осталось только в копии
        Assert.False(ArchiveCache.HasOriginal(copy));
        Directory.Delete(dir, true);
        Assert.False(ArchiveCache.HasOriginal(copy));
        saved.Remove(copy with { Keep = false }, temporaryOnly: true);                            // у спрашивавшего окна сведения устарели: копию успели сохранить
        Assert.Single(saved.Entries());
        saved.Remove(copy);
        Assert.Empty(saved.Entries());
        Assert.Throws<IOException>(() => saved.SetKeep(copy, true));
    }

    string Export(params (string Path, string Text)[] files)
    {
        var dir = Path.Combine(root, "export-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(dir);
        foreach (var (p, t) in files) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, p))!); File.WriteAllText(Path.Combine(dir, p), t); }
        File.WriteAllText(Path.Combine(dir, "result.json"), """
            { "name": "Чат", "type": "private_group", "id": 9, "messages": [
              { "id": 1, "type": "message", "date": "2026-01-01T10:00:00", "from": "Анна", "from_id": "user1", "text": "", "file": "files/план.pdf", "file_name": "план.pdf", "thumbnail": "files/план_thumb.jpg" },
              { "id": 2, "type": "message", "date": "2026-01-01T10:01:00", "from": "Анна", "from_id": "user1", "text": "без файла", "photo": "(File not included. Change data exporting settings to download.)" },
              { "id": 3, "type": "message", "date": "2026-01-01T10:02:00", "from": "Анна", "from_id": "user1", "text": "чужое", "file": "../секрет.txt", "file_name": "x" } ] }
            """);
        return dir;
    }

    [Fact]
    public async Task Saved_copy_lives_without_the_source_and_takes_only_chat_files()
    {
        File.WriteAllText(Path.Combine(root, "секрет.txt"), "тайна");
        var dir = Export(("files/план.pdf", "PDF"), ("files/план_thumb.jpg", "JPG"), ("постороннее.iso", "не из чата"));
        var saved = new ArchiveCache(Path.Combine(root, "saved"));
        var seen = new List<UnpackProgress>();
        UnpackedArchive copy;
        using (var from = ChatLoader.OpenStorage(dir)) copy = saved.Save(from, new Relay(seen.Add), Ct);
        Assert.Equal(["files/план.pdf", "files/план_thumb.jpg", "result.json"],
            Directory.GetFiles(copy.Folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(copy.Folder, f).Replace('\\', '/')).Order(StringComparer.Ordinal));
        Directory.Delete(dir, true);
        using var chat = await new ChatLoader().LoadAsync(new UnpackedStorage(copy, null), Ct);
        using (var r = new StreamReader(chat.OpenMedia(((MediaMessage)chat.Messages[0]).File))) Assert.Equal("PDF", await r.ReadToEndAsync(Ct));
        Assert.Throws<ExportException>(() => saved.Remove(copy));     // чат открыт
        chat.Dispose();
        saved.Remove(copy);
        Assert.Empty(saved.Entries());
    }

    [Fact]
    public void Cancelled_copy_leaves_nothing()
    {
        var dir = Export(("files/план.pdf", "PDF"));
        var saved = new ArchiveCache(Path.Combine(root, "saved"));
        using var from = ChatLoader.OpenStorage(dir);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => saved.Save(from, null, cts.Token));
        Assert.Empty(Directory.GetDirectories(saved.Root));
    }

    [Fact]
    public async Task Favorite_keeps_text_and_file_without_the_chat()
    {
        var dir = Export(("files/план.pdf", "PDF"), ("files/план_thumb.jpg", "JPG"));
        Favorite f, none;
        var files = Path.Combine(root, "library");
        using (var chat = await ChatLoader.LoadAsync(dir, Ct))
        {
            f = FavoriteFiles.Create(chat, chat.Messages[0], files);
            none = FavoriteFiles.Create(chat, chat.Messages[1], files);
        }
        Directory.Delete(dir, true);
        Assert.Equal("group:9", f.ChatKey);
        Assert.Equal("PDF", File.ReadAllText(FavoriteFiles.PathOf(f, f.Media!.File, files)!));
        Assert.NotNull(FavoriteFiles.PathOf(f, f.Media.Picture, files));
        Assert.Equal("без файла", none.Plain);
        Assert.NotNull(none.Media!.Missing);
        Assert.Null(FavoriteFiles.PathOf(f with { Id = "../.." }, "library.json", files));
        // ни на что не ссылаются, но только что созданы - не трогаем; старые убираем
        FavoriteFiles.Sweep(new Library(), files);
        Assert.NotNull(FavoriteFiles.PathOf(f, f.Media.File, files));
    }

    sealed class Relay(Action<UnpackProgress> on) : IProgress<UnpackProgress> { public void Report(UnpackProgress p) => on(p); }
}
