using Teletome.Cli;
using Teletome.Core;

namespace Teletome.Tests;

/* Архивы .7z: распаковка в папку программы, повторное открытие, отказ от опасных и повреждённых. Образцы - Data/archives */
public sealed class ArchiveTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("teletome-7z-").FullName;
    readonly ArchiveCache cache;
    static CancellationToken Ct => TestContext.Current.CancellationToken;
    static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "Data", "archives", name + ".7z");

    public ArchiveTests() => cache = new ArchiveCache(Path.Combine(root, "unpacked"));
    public void Dispose() => Directory.Delete(root, true);

    string Copy(string sample, string name)
    {
        var to = Path.Combine(root, name + ".7z");
        File.Copy(Sample(sample), to);
        return to;
    }

    string[] Leftovers() => Directory.Exists(cache.Root) ? Directory.GetFileSystemEntries(cache.Root, "*.part") : [];

    [Fact]
    public async Task Chat_opens_from_archive_with_its_files()
    {
        var file = Copy("export", "Мой чат");
        var seen = new List<UnpackProgress>();
        var entry = cache.Unpack(file, new Sync(seen.Add), Ct);
        Assert.Equal("Мой чат", entry.Name);
        Assert.Equal(1, seen[^1].Fraction);
        Assert.True(seen.Zip(seen.Skip(1)).All(p => p.First.Done <= p.Second.Done));
        using var chat = await new ChatLoader().LoadAsync(new UnpackedStorage(entry, file), Ct);
        Assert.Equal("Чат из архива", chat.Name);
        Assert.Equal(2, chat.Messages.Count);
        Assert.Equal(file, chat.Sources[0].Location);       // в недавних и сессии - архив, а не папка программы
        var media = Assert.IsType<Core.Model.MediaMessage>(chat.Messages[1]);
        using var r = new StreamReader(chat.OpenMedia(media.File));
        Assert.Equal("Проверка", await r.ReadToEndAsync(Ct));
        Assert.Empty(Leftovers());
    }

    [Fact]
    public void Second_time_the_archive_is_not_unpacked_again()
    {
        var file = Copy("export", "a");
        var first = cache.Unpack(file, null, Ct);
        var mark = Path.Combine(first.Folder, "mark");
        File.WriteAllText(mark, "");
        cache.Unpack(file, null, Ct);
        // та же выгрузка из другого места - та же распаковка, и теперь она известна по обоим путям
        var other = Copy("export", "b");
        cache.Unpack(other, null, Ct);
        Assert.True(File.Exists(mark));
        Assert.Single(cache.Entries());
        Assert.Single(cache.EntriesFor(file));
        Assert.Single(cache.EntriesFor(other));
        Assert.Single(cache.EntriesFor(first.Folder));
        // архив убрали, а распакованное осталось - чат открывается
        File.Delete(file);
        Assert.Equal(first.Directory, cache.Unpack(file, null, Ct).Directory);
    }

    [Fact]
    public void Removing_frees_the_folder_and_leaves_the_archive()
    {
        var file = Copy("export", "a");
        var e = cache.Unpack(file, null, Ct);
        cache.Remove(e);
        Assert.False(Directory.Exists(e.Directory));
        Assert.Empty(cache.Entries());
        Assert.Empty(Leftovers());
        Assert.True(File.Exists(file));
        // чужую папку по подложенному описанию не удаляем
        cache.Remove(e with { Directory = root });
        Assert.True(File.Exists(file));
    }

    [Theory]
    [InlineData("password", "паролем")]
    [InlineData("password-header", "паролем")]
    [InlineData("no-export", "нет result.json")]
    [InlineData("two-exports", "несколько выгрузок")]
    [InlineData("escape", "недопустимым именем")]
    [InlineData("absolute", "недопустимым именем")]
    [InlineData("unc", "недопустимым именем")]      // «//сервер/папка»: иначе чат читался бы с чужого сервера
    public void Unsuitable_archive_is_refused_with_a_reason(string sample, string reason)
    {
        var e = Assert.Throws<ExportException>(() => cache.Unpack(Copy(sample, "x"), null, Ct));
        Assert.Contains(reason, e.Message);
        Assert.Empty(cache.Entries());
        Assert.Empty(Leftovers());
        Assert.Empty(Directory.GetFiles(root, "evil.txt", SearchOption.AllDirectories));
        Assert.False(File.Exists(Path.Combine(cache.Root, "evil.txt")));
    }

    [Fact]
    public void Description_pointing_outside_is_ignored()
    {
        var e = cache.Unpack(Copy("export", "x"), null, Ct);
        var info = Path.Combine(e.Directory, "teletome-archive.json");
        File.WriteAllText(info, File.ReadAllText(info).Replace("ChatExport_test", "../../../x"));
        Directory.CreateDirectory(Path.Combine(root, "x"));
        File.Copy(Path.Combine(e.Folder, "ChatExport_test", "result.json"), Path.Combine(root, "x", "result.json"));
        Assert.Empty(cache.Entries());
    }

    [Fact]
    public void Copy_open_elsewhere_is_not_removed()
    {
        var file = Copy("export", "x");
        var e = cache.Unpack(file, null, Ct);
        using (new UnpackedStorage(e, file))
        using (new UnpackedStorage(e, file))             // читать могут двое
            Assert.Contains("другом окне", Assert.Throws<ExportException>(() => cache.Remove(e)).Message);
        Assert.True(Directory.Exists(e.Directory));
        // открыли не архив, а файл или папку внутри копии - это та же копия, она тоже занята
        var was = ArchiveCache.Default;
        ArchiveCache.Default = cache;
        try
        {
            foreach (var inside in new[] { Path.Combine(e.ExportFolder, "result.json"), e.ExportFolder, e.Folder })
                using (ChatLoader.OpenStorage(inside))
                    Assert.Throws<ExportException>(() => cache.Remove(e));
        }
        finally { ArchiveCache.Default = was; }
        cache.Remove(e);
        Assert.False(Directory.Exists(e.Directory));
        Assert.Throws<ExportException>(() => new UnpackedStorage(e, file));
    }

    [Fact]
    public void Path_that_could_not_be_recorded_is_not_promised()
    {
        var first = cache.Unpack(Copy("export", "a"), null, Ct);
        var other = Copy("export", "b");
        using (new FileStream(Path.Combine(cache.Root, "index.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var e = cache.Unpack(other, null, Ct);
            using var s = new UnpackedStorage(e, other);
            Assert.Equal(first.Folder, s.Location);      // запомнится папка копии, а не путь, по которому чат потом не найти
        }
    }

    [Fact]
    public async Task Replaced_archive_opens_the_newest_version_even_when_it_is_gone()
    {
        var file = Copy("export", "x");
        cache.Unpack(file, null, Ct);
        File.Copy(Sample("export-newer"), file, overwrite: true);
        cache.Unpack(file, null, Ct);
        Assert.Equal(2, cache.Entries().Count);
        Assert.Single(cache.EntriesFor(file));
        // прежняя версия осталась только копией: архив по её пути уже другой
        var old = cache.Entries().Single(e => !e.IsFrom(file));
        Assert.False(ArchiveCache.HasOriginal(old with { Sources = [new ArchiveSource(file, DateTime.UtcNow)] }));
        Assert.True(ArchiveCache.HasOriginal(cache.EntriesFor(file).Single()));
        File.Delete(file);
        using var chat = await new ChatLoader().LoadAsync(new UnpackedStorage(cache.Unpack(file, null, Ct), file), Ct);
        Assert.Equal(3, chat.Messages.Count);
    }

    [Fact]
    public async Task Paths_added_at_the_same_time_are_all_kept()
    {
        cache.Unpack(Copy("export", "first"), null, Ct);
        var files = Enumerable.Range(0, 12).Select(i => Copy("export", "n" + i)).ToList();
        await Task.WhenAll(files.Select(f => Task.Run(() => new ArchiveCache(cache.Root).Unpack(f, null, Ct), Ct)));
        Assert.Equal(13, Assert.Single(cache.Entries()).Sources.Count);
    }

    [Fact]
    public async Task Archive_from_a_phone_reopens_by_its_folder_at_any_depth()
    {
        var was = ArchiveCache.Default;
        ArchiveCache.Default = cache;
        try
        {
            UnpackedArchive e;
            await using (var stream = File.OpenRead(Sample("deep"))) e = cache.Unpack(stream, "С телефона", null, null, Ct);
            string location;
            using (var first = new UnpackedStorage(e, null)) location = first.Location;
            Assert.Equal("С телефона", Path.GetFileName(location));       // так чат подписан в недавних
            using var chat = await ChatLoader.LoadAsync(location, Ct);
            Assert.Equal(2, chat.Messages.Count);
        }
        finally { ArchiveCache.Default = was; }
    }

    [Fact]
    public void Too_big_dictionary_is_refused_in_plain_words()
    {
        var small = new ArchiveCache(Path.Combine(root, "small")) { DictionaryLimit = 1 };
        var e = Assert.Throws<ExportException>(() => small.Unpack(Copy("export", "x"), null, Ct));
        Assert.True(e.Message.Contains("не хватает памяти"), e.ToString());
    }

    [Fact]
    public void Symbolic_link_is_not_created()
    {
        var e = cache.Unpack(Copy("symlink", "x"), null, Ct);
        Assert.All(Directory.GetFiles(e.Folder, "*", SearchOption.AllDirectories), f => Assert.Null(new FileInfo(f).LinkTarget));
    }

    [Theory]
    [InlineData(40)]      // середина сжатых данных
    [InlineData(-1)]      // обрезанный хвост с оглавлением
    [InlineData(0)]       // пустой файл
    public void Damaged_archive_is_refused_and_leaves_nothing(int at)
    {
        var file = Copy("export", "x");
        var bytes = File.ReadAllBytes(file);
        if (at > 0) { bytes[at] ^= 0xFF; bytes[at + 60] ^= 0xFF; }
        File.WriteAllBytes(file, at == 0 ? [] : at < 0 ? bytes[..^50] : bytes);
        Assert.Throws<ExportException>(() => cache.Unpack(file, null, Ct));
        Assert.Empty(cache.Entries());
        Assert.Empty(Leftovers());
    }

    [Fact]
    public void Cancel_stops_and_leaves_nothing()
    {
        using var cts = new CancellationTokenSource();
        Assert.ThrowsAny<OperationCanceledException>(() => cache.Unpack(Copy("export", "x"), new Sync(_ => cts.Cancel()), cts.Token));
        Assert.Empty(cache.Entries());
        Assert.Empty(Leftovers());
    }

    [Fact]
    public void Abandoned_parts_are_cleaned_and_a_busy_one_is_not_touched()
    {
        Directory.CreateDirectory(Path.Combine(cache.Root, "old.part"));
        Directory.CreateDirectory(Path.Combine(cache.Root, "busy.part"));
        using var busy = new FileStream(Path.Combine(cache.Root, "busy.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        cache.Unpack(Copy("export", "x"), null, Ct);
        Assert.Equal(["busy.part"], Leftovers().Select(Path.GetFileName));
    }

    [Fact]
    public async Task Command_line_reads_an_archive()
    {
        var was = ArchiveCache.Default;
        ArchiveCache.Default = cache;
        try
        {
            var file = Copy("export", "x");
            var (o, e) = (new StringWriter(), new StringWriter());
            Assert.Equal(0, await CliApp.RunAsync(["info", file], o, e));
            Assert.Contains("Чат из архива", o.ToString());
            Assert.Contains("Распаковываю", e.ToString());
            File.Delete(file);
            Assert.True(ChatLoader.CanOpen(file));
            Assert.False(ChatLoader.CanOpen(Path.Combine(root, "нет.7z")));
        }
        finally { ArchiveCache.Default = was; }
    }

    sealed class Sync(Action<UnpackProgress> on) : IProgress<UnpackProgress> { public void Report(UnpackProgress p) => on(p); }
}
