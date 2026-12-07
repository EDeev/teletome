using System.IO.Compression;

namespace Teletome.Core;

/* Откуда читается экспорт: папка на диске, архив .zip или (на телефоне) папка, выбранная через систему. Пути — как в
   result.json, относительно папки экспорта, через «/» */
public interface IExportStorage : IDisposable
{
    /* Название для заголовка и недавних: имя папки или архива */
    string DisplayName { get; }

    /* Где лежит — для недавних и сессии: путь к папке или архиву (у системной папки на телефоне — её адрес content://) */
    string Location { get; }

    bool Exists(string path);
    Stream OpenRead(string path);
    long? Length(string path);

    /* Путь к файлу на диске, если он там есть (для открытия системой); у архива — null, файл сначала извлекается */
    string? LocalPath(string path);
}

/* Обычная папка экспорта */
public sealed class FolderStorage : IExportStorage
{
    readonly string root;

    public FolderStorage(string folder)
    {
        root = Path.GetFullPath(folder);
        if (!Directory.Exists(root)) throw new ExportException($"Папка не найдена: {folder}");
        // Сама выбранная папка может быть ссылкой — сравниваем с её настоящим местом
        if (new DirectoryInfo(root).ResolveLinkTarget(returnFinalTarget: true) is { } real) root = Path.GetFullPath(real.FullName);
    }

    public string DisplayName => Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    public string Location => root;

    public bool Exists(string path) => Resolve(path) is { } p && File.Exists(p);

    public Stream OpenRead(string path) =>
        Resolve(path) is { } p ? new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.Asynchronous)
            : throw new FileNotFoundException(path);

    public long? Length(string path) => Resolve(path) is { } p && File.Exists(p) ? new FileInfo(p).Length : null;
    public string? LocalPath(string path) => Resolve(path) is { } p && File.Exists(p) ? p : null;

    /* Путь из экспорта не должен выводить за пределы папки: в чужом result.json может оказаться «../../.ssh/id_rsa», а в
       чужой папке — символьная ссылка «photos → /home/user/Private». Поэтому проверяется и строка пути, и каждая
       символьная ссылка (или junction) по пути: её настоящая цель тоже должна лежать внутри папки экспорта */
    string? Resolve(string path)
    {
        if (string.IsNullOrEmpty(path) || Path.IsPathRooted(path)) return null;
        var full = Path.GetFullPath(Path.Combine(root, path));
        if (!Inside(full)) return null;
        var current = root;
        foreach (var part in Path.GetRelativePath(root, full).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            // Символьная ссылка (или junction) по пути — отказ: цель ссылки и её промежуточные ссылки могут вести наружу,
            // а Telegram сам ссылок в выгрузку не кладёт
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.Exists && info.LinkTarget is not null) return null;
        }
        return full;
    }

    bool Inside(string full)
    {
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    public void Dispose() { }
}

/* Экспорт одним архивом .zip — удобно перенести на телефон. Папка экспорта может лежать в архиве не в корне, а внутри
   одной папки (так получается, если сжать саму папку) — тогда пути отсчитываются от неё */
public sealed class ZipStorage : IExportStorage
{
    readonly ZipArchive zip;
    readonly Dictionary<string, ZipArchiveEntry> entries = new(StringComparer.Ordinal);
    readonly object gate = new();

    public ZipStorage(Stream stream, string displayName, string location)
    {
        try { zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false); }
        catch (InvalidDataException e) { stream.Dispose(); throw new ExportException("Это не архив .zip или он повреждён", e); }
        DisplayName = displayName;
        Location = location;
        string prefix;
        try { prefix = FindRoot(zip); }
        catch { zip.Dispose(); throw; }   // отказ (нет выгрузки, их несколько) — архив не держим открытым
        foreach (var e in zip.Entries)
        {
            var name = e.FullName.Replace('\\', '/');
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.EndsWith('/')) continue;
            entries[name[prefix.Length..]] = e;
        }
    }

    public static ZipStorage Open(string file) =>
        new(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read), Path.GetFileNameWithoutExtension(file), Path.GetFullPath(file));

    public string DisplayName { get; }
    public string Location { get; }

    public bool Exists(string path) => entries.ContainsKey(Normalize(path));
    public long? Length(string path) => entries.TryGetValue(Normalize(path), out var e) ? e.Length : null;
    public string? LocalPath(string path) => null;

    /* Файлы больше этого распаковываются во временный файл, а не в память (result.json крупного канала, видео) */
    const long InMemory = 16L << 20;

    /* Предел распаковки одного файла: маленький архив с хорошо сжимаемыми данными («zip-бомба») не должен занять диск */
    const long MaxEntry = 4L << 30;

    /* ZipArchive не разрешает читать два файла одновременно — файл копируется под замком: небольшой — в память, большой —
       во временный файл, который удаляется при закрытии потока. Размер считается по фактически прочитанным байтам:
       заявленному в архиве верить нельзя */
    public Stream OpenRead(string path)
    {
        if (!entries.TryGetValue(Normalize(path), out var e)) throw new FileNotFoundException(path);
        lock (gate)
        {
            using var s = e.Open();
            Stream copy = e.Length > InMemory
                ? new FileStream(Path.Combine(Path.GetTempPath(), "teletome-" + Guid.NewGuid().ToString("N")), FileMode.CreateNew, FileAccess.ReadWrite,
                    FileShare.None, 1 << 16, FileOptions.DeleteOnClose)
                : new MemoryStream(e.Length is > 0 and < int.MaxValue ? (int)e.Length : 0);
            try
            {
                var buffer = new byte[1 << 16];
                long total = 0;
                for (int n; (n = s.Read(buffer)) > 0;)
                {
                    total += n;
                    if (total > MaxEntry) throw new ExportException($"Файл {path} в архиве распаковывается больше чем в 4 ГБ — архив повреждён или подложен");
                    if (copy is MemoryStream && total > InMemory)
                    {
                        // Заявленный размер оказался меньше настоящего — переносим в файл
                        var file = new FileStream(Path.Combine(Path.GetTempPath(), "teletome-" + Guid.NewGuid().ToString("N")), FileMode.CreateNew,
                            FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose);
                        copy.Position = 0;
                        copy.CopyTo(file);
                        copy.Dispose();
                        copy = file;
                    }
                    copy.Write(buffer, 0, n);
                }
                copy.Position = 0;
                return copy;
            }
            catch
            {
                copy.Dispose();
                throw;
            }
        }
    }

    static string Normalize(string path) => path.Replace('\\', '/').TrimStart('/');

    /* Папка внутри архива, где лежит result.json. Несколько выгрузок в одном архиве — не угадываем, какую открыть, а просим
       распаковать или открыть их как отдельные выгрузки (тогда они склеятся, если это один чат) */
    static string FindRoot(ZipArchive zip)
    {
        var roots = zip.Entries.Select(e => e.FullName.Replace('\\', '/'))
            .Where(n => n == "result.json" || n.EndsWith("/result.json", StringComparison.Ordinal))
            .Select(n => n[..^"result.json".Length]).Distinct().OrderBy(n => n.Length).ToList();
        return ExportRoot.Pick(roots, "архиве");
    }

    public void Dispose() => zip.Dispose();
}

/* Выбор папки выгрузки среди найденных result.json (архив, системная папка телефона). Одна — она; несколько — ошибка с
   перечнем: какую открыть, решает человек */
public static class ExportRoot
{
    public static string Pick(IReadOnlyList<string> roots, string where) => roots.Count switch
    {
        0 => throw new ExportException($"В {where} нет result.json — нужен экспорт Telegram Desktop в формате JSON (или «HTML и JSON»)"),
        1 => roots[0],
        _ => throw new ExportException($"В {where} несколько выгрузок — откройте их по отдельности (одну или все сразу — склеятся, если это один чат):\n  " +
                                       string.Join("\n  ", roots.Select(r => r.Length == 0 ? "(корень)" : r.TrimEnd('/')))),
    };
}

/* Не удалось открыть экспорт: понятная причина для окна и командной строки */
public sealed class ExportException(string message, Exception? inner = null) : Exception(message, inner);
