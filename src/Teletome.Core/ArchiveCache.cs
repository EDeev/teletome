using System.Security.Cryptography;
using System.Text.Json;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace Teletome.Core;

/* Ход распаковки архива: сколько байт записано и сколько будет всего */
public sealed record UnpackProgress(string Archive, long Done, long Total)
{
    /* Done и Total - файлы, а не байты: размеры узнать нельзя */
    public bool ByFiles { get; init; }
    public double Fraction => Total > 0 ? Math.Clamp((double)Done / Total, 0, 1) : 1;
}

/* Путь архива и когда по нему в последний раз открывали именно это содержимое (UTC) */
public sealed record ArchiveSource(string Path, DateTime Opened);

/* Распакованный архив в папке программы. Sources - пути архивов с этим содержимым (один файл могли открыть из разных мест) */
public sealed record UnpackedArchive(string Directory, string Name, IReadOnlyList<ArchiveSource> Sources, string Root, long Bytes, bool Keep = false)
{
    public bool IsFrom(string path) => OpenedFrom(path) is not null;
    public DateTime? OpenedFrom(string path) => Sources.FirstOrDefault(s => ArchiveCache.PathComparer.Equals(s.Path, path))?.Opened;

    /* Папка с содержимым: названа как архив, чтобы в списке недавних было понятное имя */
    public string Folder => Path.Combine(Directory, Name);

    /* Папка выгрузки внутри содержимого (где лежит result.json) */
    public string ExportFolder => Root.Length == 0 ? Folder : Path.Combine(Folder, Root.Replace('/', Path.DirectorySeparatorChar));
}

/* Архивы .7z. Файлы в них обычно сжаты одним сплошным блоком: чтобы достать последний, надо прочитать все до него. Поэтому
   архив распаковывается один раз целиком в папку программы, а дальше чат открывается как обычная папка.
   Папка архива называется по отпечатку содержимого: тот же архив второй раз не распаковывается, изменённый - распакуется
   заново. Распаковка идёт в папку с .part на конце и переименовывается в самом конце, недоделанная за готовую не сойдёт */
public sealed class ArchiveCache(string root)
{
    const string InfoFile = "teletome-archive.json", PartSuffix = ".part", LockSuffix = ".lock", UseSuffix = ".use";
    const int MaxEntries = 1_000_000;

    /* Сколько места на диске должно остаться после распаковки */
    const long Reserve = 200L << 20;

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /* Папка программы по умолчанию; снимки экрана и тесты подставляют свою */
    public static ArchiveCache Default { get; set; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Teletome", "unpacked"));

    /* Копии чатов, сохранённые по просьбе: то же устройство папок, но сами собой они не появляются и вместе с распакованными
       архивами не чистятся */
    public static ArchiveCache Saved { get; set; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Teletome", "saved"));

    public string Root { get; } = Path.GetFullPath(root);

    /* Сколько памяти можно занять словарём архива: он держится в памяти целиком. У компьютера запас большой, а телефон
       закрывает приложение, которое заняло слишком много */
    internal long? DictionaryLimit { get; set; }

    static long DefaultDictionaryLimit()
    {
        if (!OperatingSystem.IsAndroid()) return Math.Clamp(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 4, 64L << 20, 1L << 30);
        // На Android .NET сообщает о сотнях мегабайт вместо всей памяти - спрашиваем у системы. Словарь при росте
        // переписывается в новый, вдвое больший, поэтому свободного нужно примерно втрое больше его самого
        var (total, free) = DeviceMemory();
        return Math.Clamp(Math.Min(total / 12, free / 3), 64L << 20, 1L << 30);
    }

    static (long Total, long Free) DeviceMemory()
    {
        long total = 0, free = 0;
        try
        {
            foreach (var line in File.ReadLines("/proc/meminfo"))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2 || !long.TryParse(parts[1], out var kb)) continue;
                if (parts[0] == "MemTotal:") total = kb << 10;
                else if (parts[0] == "MemAvailable:") free = kb << 10;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return (total, free);
    }

    public static bool IsArchive(string path) => path.EndsWith(".7z", StringComparison.OrdinalIgnoreCase);

    // ---- что уже распаковано ----

    public IReadOnlyList<UnpackedArchive> Entries()
    {
        if (!Directory.Exists(Root)) return [];
        try
        {
            return Directory.GetDirectories(Root).Where(d => !d.EndsWith(PartSuffix, StringComparison.Ordinal)).Select(Read).OfType<UnpackedArchive>().ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }   // папка недоступна - значит, и копий нет
    }

    /* Распакованные архивы, из которых открывается этот путь: сам архив или папка внутри хранилища (выбранный через систему
       телефона архив пути не имеет, поэтому в недавних стоит распакованная папка) */
    public IReadOnlyList<UnpackedArchive> EntriesFor(string path)
    {
        if (path.Contains("://", StringComparison.Ordinal)) return [];
        var full = Path.GetFullPath(path);
        return Entries().Where(e => e.IsFrom(full) || PathComparer.Equals(full, e.Directory) || Inside(full, e.Directory)).ToList();
    }

    /* Копия, внутри которой лежит этот путь: папка копии, вложенная папка, сам result.json. null - путь не из хранилища */
    public UnpackedArchive? Owner(string path)
    {
        if (path.Contains("://", StringComparison.Ordinal)) return null;
        var full = Path.GetFullPath(path);
        return Inside(full, Root) ? Entries().FirstOrDefault(e => PathComparer.Equals(full, e.Directory) || Inside(full, e.Directory)) : null;
    }

    /* Отметка «копия открыта»: держится, пока открыт чат. Видна и другим окнам Teletome, поэтому чужую копию не удалить */
    internal static FileStream Hold(UnpackedArchive e) =>
        new(e.Directory + UseSuffix, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read, 1);

    /* Есть ли на диске то, из чего сделана копия: нет - она единственная. Сверяется содержимое: по тому же пути могла лечь уже
       другая выгрузка. У архива .7z сравнивается отпечаток, у папки и .zip - сам
       result.json и размеры вложений. Читает выгрузку целиком, поэтому вызывать в фоне */
    public static bool HasOriginal(UnpackedArchive e) => e.Sources.Any(s =>
    {
        try
        {
            if (IsArchive(s.Path) && !Directory.Exists(s.Path))
            {
                if (!File.Exists(s.Path)) return false;
                using var f = OpenFile(s.Path);
                return Fingerprint(f) == Path.GetFileName(e.Directory);
            }
            if (s.Path.Contains("://", StringComparison.Ordinal) || Default.Owner(s.Path) is not null || Saved.Owner(s.Path) is not null) return false;
            using var from = ChatLoader.OpenStorage(s.Path);
            foreach (var file in Directory.EnumerateFiles(e.ExportFolder, "*", SearchOption.AllDirectories))
                if (from.Length(Path.GetRelativePath(e.ExportFolder, file).Replace(Path.DirectorySeparatorChar, '/')) != new FileInfo(file).Length) return false;
            using var there = from.OpenRead("result.json");
            using var here = File.OpenRead(Path.Combine(e.ExportFolder, "result.json"));
            return SameBytes(there, here);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or ExportException) { return false; }
    });

    static bool SameBytes(Stream a, Stream b)
    {
        byte[] x = new byte[1 << 17], y = new byte[1 << 17];
        while (true)
        {
            var n = a.ReadAtLeast(x, x.Length, throwOnEndOfStream: false);
            if (n != b.ReadAtLeast(y, y.Length, throwOnEndOfStream: false) || !x.AsSpan(0, n).SequenceEqual(y.AsSpan(0, n))) return false;
            if (n < x.Length) return true;
        }
    }

    /* Удаление нескольких копий заодно с правкой списка чатов: или все, или ни одной. Begin только переименовывает папки (это
       мгновенно), поэтому его можно отменить, пока список не записан; сами файлы стирает Finish */
    public sealed class Removal
    {
        readonly List<(string From, string Trash, FileStream Gate)> moved = [];

        public static Removal Begin(IEnumerable<UnpackedArchive> entries)
        {
            var r = new Removal();
            var uses = new List<FileStream>();
            try
            {
                var list = entries.Where(e => Directory.Exists(e.Directory)).ToList();
                foreach (var e in list)
                    try { uses.Add(new FileStream(e.Directory + UseSuffix, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose)); }
                    catch (IOException x) { throw new ExportException($"Копия «{e.Name}» открыта в другом окне Teletome, поэтому не удалена", x); }
                foreach (var e in list)
                {
                    var key = Path.Combine(Path.GetDirectoryName(e.Directory)!, Guid.NewGuid().ToString("N"));
                    var gate = new FileStream(key + LockSuffix, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);   // чтобы уборка в другом окне не приняла папку за брошенную
                    try { Directory.Move(e.Directory, key + PartSuffix); } catch { gate.Dispose(); throw; }
                    r.moved.Add((e.Directory, key + PartSuffix, gate));
                }
                return r;
            }
            catch { r.Undo(); throw; }
            finally { foreach (var u in uses) u.Dispose(); }
        }

        public void Undo()
        {
            foreach (var (from, trash, gate) in moved)
                try { Directory.Move(trash, from); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } finally { gate.Dispose(); }
            moved.Clear();
        }

        public void Finish()
        {
            try { foreach (var (_, trash, _) in moved) Directory.Delete(trash, recursive: true); }
            finally { foreach (var m in moved) m.Gate.Dispose(); moved.Clear(); }
        }
    }

    /* Удалить распакованное. Сначала переименование: прерванное удаление не оставит половину папки под видом готовой.
       temporaryOnly - не трогать, если копию тем временем сохранили (могло другое окно) */
    public void Remove(UnpackedArchive e, bool temporaryOnly = false)
    {
        if (!Inside(e.Directory, Root) || !Directory.Exists(e.Directory)) return;
        FileStream use;
        try { use = new FileStream(e.Directory + UseSuffix, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
        catch (IOException x) { throw new ExportException($"Копия «{e.Name}» открыта в другом окне Teletome, поэтому не удалена", x); }
        using var _ = use;
        var trash = Path.Combine(Root, Guid.NewGuid().ToString("N") + PartSuffix);
        using (WaitIndex())
        {
            if (temporaryOnly && Read(e.Directory) is { Keep: true }) return;
            Directory.Move(e.Directory, trash);
        }
        Directory.Delete(trash, recursive: true);
    }

    // ---- распаковка ----

    /* Архив на диске. Если самого файла уже нет, а распакованное осталось, чат всё равно открывается */
    public UnpackedArchive Unpack(string archive, IProgress<UnpackProgress>? progress = null, CancellationToken ct = default)
    {
        var full = Path.GetFullPath(archive);
        if (!File.Exists(full))
            return Entries().Where(e => e.IsFrom(full)).MaxBy(e => e.OpenedFrom(full)) ?? throw new ExportException($"Архив не найден: {archive}");
        using var stream = OpenFile(full);
        return Unpack(stream, Path.GetFileNameWithoutExtension(full), full, progress, ct);
    }

    static FileStream OpenFile(string path)
    {
        try { return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ExportException($"Архив не открылся: {e.Message}", e);
        }
    }

    /* Архив потоком (нужна перемотка): с телефона, где пути к файлу нет, - тогда source равен null */
    public UnpackedArchive Unpack(Stream stream, string name, string? source, IProgress<UnpackProgress>? progress = null, CancellationToken ct = default)
    {
        var key = Fingerprint(stream);
        var dir = Path.Combine(Root, key);
        if (Read(dir) is { } ready) return Remember(ready, source);

        PrivateFiles.CreateDirectory(Root);
        // Два окна Teletome не распаковывают один архив одновременно: второе честно говорит, почему ждать
        FileStream gate;
        try { gate = new FileStream(dir + LockSuffix, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
        catch (IOException e) { throw new ExportException("Этот архив уже распаковывается в другом окне Teletome", e); }
        using (gate)
        {
            if (Read(dir) is { } done) return Remember(done, source);   // распаковали, пока ждали замок
            DeleteAbandoned(key);
            var part = dir + PartSuffix;
            try
            {
                var entry = Extract(stream, SafeName(name), part, dir, progress, ct);
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);   // папка без описания - не наша распаковка
                Directory.Move(part, dir);
                // Словарь большого архива - сотни мегабайт; телефону их лучше вернуть сразу, а не когда соберётся сборщик мусора
                if (OperatingSystem.IsAndroid() && stream.Length > 64L << 20) GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                return Remember(entry, source);
            }
            catch
            {
                TryDelete(part);
                throw;
            }
        }
    }

    UnpackedArchive Extract(Stream stream, string name, string part, string final, IProgress<UnpackProgress>? progress, CancellationToken ct)
    {
        var folder = Path.Combine(part, name);
        try
        {
            stream.Position = 0;
            DictionarySizeLimits.Lzma = DictionarySizeLimits.Lzma2 = DictionaryLimit ?? DefaultDictionaryLimit();   // свободная память меняется - считаем каждый раз
            using var archive = SevenZipArchive.OpenArchive(stream, new ReaderOptions { LeaveStreamOpen = true });
            var entries = archive.Entries.ToList();
            if (archive.IsEncrypted || entries.Any(e => e.IsEncrypted)) throw Encrypted(null);
            if (entries.Count > MaxEntries) throw new ExportException("В архиве больше миллиона файлов: это не похоже на выгрузку чата");
            var total = entries.Where(e => !e.IsDirectory).Sum(e => Math.Max(0, e.Size));
            // Нет выгрузки внутри (или их несколько) - узнаём до распаковки, а не после
            var exportRoot = ExportRoot.Pick(entries.Where(e => !e.IsDirectory).Select(e => string.Join('/', Parts(e.Key)))
                .Where(k => k == "result.json" || k.EndsWith("/result.json", StringComparison.Ordinal))
                .Select(k => k[..^"result.json".Length]).Distinct().OrderBy(k => k.Length).ToList(), "архиве").TrimEnd('/');
            CheckSpace(total);

            PrivateFiles.CreateDirectory(folder);
            progress?.Report(new UnpackProgress(name, 0, total));
            long written = 0, reported = 0;
            var step = Math.Max(1 << 20, total / 200);
            var buffer = new byte[1 << 17];
            using var reader = archive.ExtractAllEntries();
            while (reader.MoveToNextEntry())
            {
                ct.ThrowIfCancellationRequested();
                var e = reader.Entry;
                if (e.IsDirectory) continue;
                var target = Target(folder, e.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var crc = Crc32.Start;
                long size = 0;
                using (var input = reader.OpenEntryStream())
                // Обычный файл, даже если в архиве записана символьная ссылка: ссылки наружу из чужого архива не создаются
                using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                    for (int n; (n = input.Read(buffer, 0, buffer.Length)) > 0;)
                    {
                        ct.ThrowIfCancellationRequested();
                        size += n;
                        if (size > e.Size) throw Damaged(null);   // заявленному размеру верить нельзя: по нему считали место
                        output.Write(buffer, 0, n);
                        crc = Crc32.Append(crc, buffer.AsSpan(0, n));
                        written += n;
                        if (written - reported < step) continue;
                        reported = written;
                        CheckSpace(total - written);   // место могла занять другая программа или второе окно
                        progress?.Report(new UnpackProgress(name, written, total));
                    }
                if (size != e.Size || e.Crc != 0 && Crc32.Finish(crc) != unchecked((uint)e.Crc)) throw Damaged(null);
            }
            progress?.Report(new UnpackProgress(name, total, total));
            var info = new Info(name, [], exportRoot, total);   // путь допишет Remember, под общим замком
            Write(part, info);
            return info.In(final);
        }
        catch (Exception e) when (e is OperationCanceledException or ExportException) { throw; }
        catch (Exception e) when (e is SharpCompress.Common.CryptographicException) { throw Encrypted(e); }
        catch (Exception e) when (e is OutOfMemoryException || e is InvalidFormatException && e.Message.Contains("dictionary", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExportException("Для распаковки этого архива не хватает памяти устройства. Распакуйте его на компьютере и откройте папку или архив .zip", e);
        }
        catch (Exception e) when (e is EndOfStreamException or SharpCompressException or InvalidDataException or IndexOutOfRangeException
                                      or ArgumentException or InvalidOperationException or NotSupportedException or NullReferenceException or OverflowException) { throw Damaged(e); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new ExportException($"Архив не распаковался: {e.Message}", e); }
    }

    static ExportException Damaged(Exception? e) => new("Архив .7z повреждён или скопирован не до конца", e);
    static ExportException Encrypted(Exception? e) => new("Архив .7z защищён паролем. Распакуйте его сами и откройте папку", e);

    void CheckSpace(long total)
    {
        long free;
        try { free = new DriveInfo(Root).AvailableFreeSpace; }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return; }   // не узнали - ошибку записи покажет сама распаковка
        if (total > free - Reserve)
            throw new ExportException($"Не хватает места: распакованный архив займёт {Megabytes(total)}, свободно {Megabytes(free)}");
    }

    static string Megabytes(long b) => $"{Math.Max(1, b >> 20):N0} МБ";

    /* Части пути из архива. Имя из чужого архива не должно выводить за папку распаковки: «..», путь от корня или сетевой
       («//сервер/папка»), диск, поток NTFS. И запись файлов, и папка выгрузки считаются только из этих частей */
    static string[] Parts(string? key)
    {
        var name = (key ?? "").Replace('\\', '/');
        var parts = name.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || name.StartsWith('/') || parts.Any(p => p is "." or ".." || p.Contains('\0') || OperatingSystem.IsWindows() && p.Contains(':')))
            throw BadName(key);
        return parts;
    }

    static string Target(string folder, string? key)
    {
        var full = Path.GetFullPath(Path.Combine([folder, .. Parts(key)]));
        return Inside(full, folder) ? full : throw BadName(key);
    }

    static ExportException BadName(string? key) => new($"В архиве файл с недопустимым именем: {key}. Такой архив Teletome не распаковывает");

    static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    internal static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    static bool Inside(string path, string folder) => path.StartsWith(folder + Path.DirectorySeparatorChar, PathComparison);

    /* Имя папки из имени архива: без знаков, недопустимых в какой-либо системе, и не длиннее 100 знаков */
    static string SafeName(string name)
    {
        var s = new string(name.Select(c => c < ' ' || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
        if (s.Length > 100) s = s[..100].TrimEnd(' ', '.');
        return s.Length == 0 ? "Архив" : s;
    }

    /* Отпечаток содержимого: размер, начало и конец файла. В начале .7z лежит контрольная сумма оглавления, а в конце само
       оглавление с суммами всех файлов, поэтому читать весь архив не нужно */
    static string Fingerprint(Stream s)
    {
        const int Chunk = 1 << 20;
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(BitConverter.GetBytes(s.Length));
        var buffer = new byte[(int)Math.Min(Chunk, s.Length)];
        foreach (var at in new[] { 0, Math.Max(0, s.Length - Chunk) })
        {
            s.Position = at;
            s.ReadExactly(buffer);
            sha.AppendData(buffer);
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset())[..24];
    }

    // ---- копия чата по просьбе ----

    /* Оставить распакованное навсегда (чат из .7z «сохранён») или снова считать временным */
    public UnpackedArchive SetKeep(UnpackedArchive e, bool keep)
    {
        using var gate = WaitIndex();
        var now = (Read(e.Directory) ?? throw new IOException($"распакованной копии «{e.Name}» уже нет")) with { Keep = keep };
        Write(now.Directory, Info.Of(now));
        return now;
    }

    /* Скопировать выгрузку в папку программы: result.json и файлы, на которые он ссылается. Остальное содержимое папки не
       берётся: result.json могли положить, например, прямо в «Загрузки» */
    public UnpackedArchive Save(IExportStorage from, IProgress<UnpackProgress>? progress = null, CancellationToken ct = default)
    {
        var dir = Path.Combine(Root, Guid.NewGuid().ToString("N")[..24]);
        var part = dir + PartSuffix;
        var name = SafeName(from.DisplayName);
        var folder = Path.Combine(part, name);
        try
        {
            PrivateFiles.CreateDirectory(Root);
            using var gate = new FileStream(dir + LockSuffix, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            DeleteAbandoned(Path.GetFileName(dir));
            var files = ExportFiles.Of(from);
            var sizes = files.Select(from.Length).ToList();
            var known = sizes.All(s => s is not null);          // в системной папке телефона размеры неизвестны - ход по числу файлов
            var total = sizes.Sum(s => s ?? 0);
            CheckSpace(total);
            PrivateFiles.CreateDirectory(folder);
            var buffer = new byte[1 << 17];
            long written = 0, reported = 0;
            var step = Math.Max(1 << 20, total / 200);
            for (var i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var target = Target(folder, files[i]);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using (var input = from.OpenRead(files[i]))
                using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                    for (int n; (n = input.Read(buffer, 0, buffer.Length)) > 0;)
                    {
                        ct.ThrowIfCancellationRequested();
                        output.Write(buffer, 0, n);
                        written += n;
                        if (!known || written - reported < step) continue;
                        reported = written;
                        CheckSpace(Math.Max(0, total - written));
                        progress?.Report(new UnpackProgress(name, written, total));
                    }
                if (!known) progress?.Report(new UnpackProgress(name, i + 1, files.Count) { ByFiles = true });
            }
            Write(part, new Info(name, [new ArchiveSource(from.Location, DateTime.UtcNow)], "", written, Keep: true));
            Directory.Move(part, dir);
            return Read(dir) ?? throw new ExportException("Копия чата не записалась");
        }
        catch (Exception e)
        {
            TryDelete(part);
            if (e is IOException or UnauthorizedAccessException) throw new ExportException($"Копия чата не сохранилась: {e.Message}", e);
            throw;
        }
    }

    // ---- описание распакованного ----

    sealed record Info(string Name, IReadOnlyList<ArchiveSource> Sources, string Root, long Bytes, bool Keep = false)
    {
        public static Info Of(UnpackedArchive e) => new(e.Name, e.Sources, e.Root, e.Bytes, e.Keep);
        public UnpackedArchive In(string dir) => new(dir, Name, Sources, Root, Bytes, Keep);
    }

    static UnpackedArchive? Read(string dir)
    {
        try
        {
            var file = Path.Combine(dir, InfoFile);
            if (!File.Exists(file)) return null;
            if (JsonSerializer.Deserialize<Info>(File.ReadAllText(file), Json) is not { Name.Length: > 0, Sources: not null, Root: not null } i) return null;
            var e = i.In(dir);
            // Описание лежит на диске, его могли поправить: папка выгрузки обязана быть внутри этой копии
            if (i.Name != SafeName(i.Name) || Path.GetFullPath(e.ExportFolder) is var f && f != e.Folder && !Inside(f, e.Folder)) return null;
            return File.Exists(Path.Combine(e.ExportFolder, "result.json")) ? e : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    /* Запись через временный файл и замену: оборванная не испортит прежнее описание */
    static void Write(string dir, Info info)
    {
        var tmp = Path.Combine(dir, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(info, Json));
            File.Move(tmp, Path.Combine(dir, InfoFile), overwrite: true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    /* Запомнить, что по этому пути лежит это содержимое: так чат найдётся, даже если файл потом уберут. Заменили архив новой
       выгрузкой - путь переходит к новой копии: сначала записывается она со свежим временем, потом путь убирается у старой.
       Старую не удалось поправить (занята) - не страшно: из нескольких выбирается открытая последней. Не записалась сама
       новая - в описании пути не будет, и чат запомнится по папке копии (UnpackedStorage) */
    UnpackedArchive Remember(UnpackedArchive e, string? source)
    {
        if (source is null) return e;
        try
        {
            using var gate = WaitIndex();
            var holders = Entries().Where(o => o.IsFrom(source)).ToList();
            if (holders.Count == 1 && holders[0].Directory == e.Directory) return holders[0];
            var now = Read(e.Directory) ?? e;   // список мог дополнить другой процесс - берём свежий
            now = now with { Sources = [.. Without(now, source), new ArchiveSource(source, DateTime.UtcNow)] };
            Write(now.Directory, Info.Of(now));
            foreach (var old in holders.Where(o => o.Directory != e.Directory))
            {
                try { Write(old.Directory, Info.Of(old with { Sources = Without(old, source) })); }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
            }
            return now;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            // Путь остался у старой копии или не записан нигде: по нему эту копию не найти, поэтому в ответе его нет
            return e with { Sources = [] };
        }
    }

    static IReadOnlyList<ArchiveSource> Without(UnpackedArchive e, string path) => e.Sources.Where(s => !PathComparer.Equals(s.Path, path)).ToList();

    /* Описания правит один процесс за раз; правка занимает миллисекунды, поэтому ждём недолго */
    FileStream WaitIndex()
    {
        for (var i = 0; ; i++)
        {
            try { return new FileStream(Path.Combine(Root, "index.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1); }
            catch (IOException) when (i < 100) { Thread.Sleep(20); }
        }
    }

    /* Следы прерванных распаковок и удалений. Чужую текущую распаковку не трогаем: её замок занят */
    void DeleteAbandoned(string own)
    {
        foreach (var part in Directory.EnumerateDirectories(Root, "*" + PartSuffix))
        {
            var key = Path.GetFileName(part)[..^PartSuffix.Length];
            if (key == own) { TryDelete(part); continue; }
            try
            {
                using var gate = new FileStream(Path.Combine(Root, key + LockSuffix), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                TryDelete(part);
            }
            catch (IOException) { }
        }
    }

    static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/* Контрольная сумма CRC-32 (та же, что в .7z и .zip): библиотека архива её не сверяет */
static class Crc32
{
    public const uint Start = 0xFFFFFFFF;
    static readonly uint[] Table = Build();

    static uint[] Build()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    public static uint Append(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var b in data) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    public static uint Finish(uint crc) => crc ^ 0xFFFFFFFF;
}

/* Чат из распакованного архива: файлы читаются из папки, а в недавних, сессии и «Выгрузке» стоит сам архив */
public sealed class UnpackedStorage : IExportStorage
{
    readonly FolderStorage files;
    readonly FileStream use;

    /* source - путь архива; null, если его нет (выбран через систему телефона). Тогда чат запоминается по папке копии */
    public UnpackedStorage(UnpackedArchive archive, string? source)
    {
        try { use = ArchiveCache.Hold(archive); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new ExportException("Распакованная копия этого архива сейчас удаляется. Откройте его ещё раз", e); }
        try { files = new FolderStorage(archive.ExportFolder); }
        catch { use.Dispose(); throw; }
        Archive = archive;
        var known = source is null ? null : Path.GetFullPath(source);
        if (known is not null && !archive.IsFrom(known)) known = null;
        DisplayName = known is null ? archive.Name : Path.GetFileNameWithoutExtension(known);
        Location = known ?? archive.Folder;
    }

    public UnpackedArchive Archive { get; }
    public string DisplayName { get; }
    public string Location { get; }
    public bool Exists(string path) => files.Exists(path);
    public Stream OpenRead(string path) => files.OpenRead(path);
    public long? Length(string path) => files.Length(path);
    public string? LocalPath(string path) => files.LocalPath(path);
    public void Dispose() { files.Dispose(); use.Dispose(); }
}
