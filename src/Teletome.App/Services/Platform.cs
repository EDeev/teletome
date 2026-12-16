using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.Services;

/* Выбранный архив: путь на диске или, на телефоне, поток без пути. Открывается потом, в фоне: .7z распаковывается не сразу */
public sealed record PickedArchive(string? Path, string Name, string Address, Func<Task<Stream>> Read)
{
    public async Task<IExportStorage> OpenAsync(IProgress<UnpackProgress> progress, CancellationToken ct)
    {
        if (Path is not null) return ChatLoader.OpenStorage(Path, progress, ct);
        // Телефон: файл без пути на диске - копируем во временную папку, архиву нужен поток с перемоткой
        var seven = ArchiveCache.IsArchive(Name);
        var copy = new FileStream(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "teletome-" + Guid.NewGuid().ToString("N")), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose);
        try
        {
            await using (var src = await Read()) await src.CopyToAsync(copy, 1 << 17, ct);
            copy.Position = 0;
            var name = System.IO.Path.GetFileNameWithoutExtension(Name);
            if (!seven) return new ZipStorage(copy, name, Address);
            var unpacked = ArchiveCache.Default.Unpack(copy, name, null, progress, ct);
            await copy.DisposeAsync();
            return new UnpackedStorage(unpacked, null);
        }
        catch { await copy.DisposeAsync(); throw; }
    }
}

/* То, что зависит от устройства: выбор папки или архива, открытие ссылок и файлов системой. Окно и телефон дают свою
   реализацию через TopLevel (StorageProvider, Launcher) — она одинакова, отличается только то, есть ли путь на диске */
public interface IPlatform
{
    Task<IReadOnlyList<IExportStorage>> PickFoldersAsync();
    Task<IReadOnlyList<PickedArchive>> PickArchivesAsync();
    Task OpenUrlAsync(string url);

    /* Открыть файл экспорта системой (видео, документ): с диска — как есть, из архива — через временную копию */
    Task OpenFileAsync(Chat chat, MediaFile file);

    /* Открыть системой файл из папки программы (вложение избранного) */
    Task OpenLocalAsync(string path);

    /* Выбрать картинку для своего вида чата или папки; null - отменили */
    Task<Stream?> PickImageAsync();

    /* Сохранить файл (сессия): поток для записи и путь на диске, если он есть; null — отменили */
    Task<(Stream Stream, string? Path)?> PickSaveAsync(string title, string suggestedName, string extension);

    /* Открыть файл сессии: поток и путь на диске, если он есть */
    Task<(Stream Stream, string? Path)?> PickOpenAsync(string title, string extension);

    /* Выбрать папку на диске (куда сохранять); null — отменили, пустая строка — выбрали, но у папки нет пути (телефон, content://) */
    Task<string?> PickFolderPathAsync(string title);

    /* Папка, которую окна сохранения предлагают первой (настройка «Папка для сохранений») */
    string? SaveFolder { get; set; }
}

public sealed class TopLevelPlatform(Func<TopLevel?> topLevel) : IPlatform
{
    public string? SaveFolder { get; set; }

    public async Task<string?> PickFolderPathAsync(string title)
    {
        if (topLevel()?.StorageProvider is not { CanPickFolder: true } sp) return null;
        var picked = await sp.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return picked.Count == 0 ? null : picked[0].TryGetLocalPath() ?? "";
    }

    /* Папка из настроек для окна сохранения; пропала — окно откроется там, где предложит система */
    public static async Task<IStorageFolder?> StartFolderAsync(IStorageProvider sp, string? path) =>
        path is not null && Directory.Exists(path) ? await sp.TryGetFolderFromPathAsync(path) : null;

    public async Task<IReadOnlyList<IExportStorage>> PickFoldersAsync()
    {
        if (topLevel()?.StorageProvider is not { CanPickFolder: true } sp) return [];
        var picked = await sp.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Папка экспорта Telegram", AllowMultiple = true });
        var list = new List<IExportStorage>();
        try
        {
            foreach (var f in picked)
            {
                if (f.TryGetLocalPath() is { } local) list.Add(ChatLoader.OpenStorage(local));
                else list.Add(await StorageFolderExport.OpenAsync(f));
            }
            return list;
        }
        catch { foreach (var s in list) s.Dispose(); throw; }   // одна папка не подошла - остальные не держим открытыми
    }

    public async Task<IReadOnlyList<PickedArchive>> PickArchivesAsync()
    {
        if (topLevel()?.StorageProvider is not { CanOpen: true } sp) return [];
        var picked = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Архив экспорта Telegram",
            AllowMultiple = true,
            // Android выбирает по MIME, а .7z у разных файловых программ назван по-разному, бывает и просто «двоичный файл»
            FileTypeFilter = [new FilePickerFileType("Архивы .zip и .7z") { Patterns = ["*.zip", "*.7z"], MimeTypes = ["application/zip", "application/x-7z-compressed", "application/octet-stream"] }],
        });
        return picked.Select(f => new PickedArchive(f.TryGetLocalPath(), f.Name, f.Path.ToString(), f.OpenReadAsync)).ToList();
    }

    public async Task OpenUrlAsync(string url)
    {
        if (topLevel()?.Launcher is { } l && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto" or "tel")
            await l.LaunchUriAsync(uri);
    }

    public async Task<(Stream Stream, string? Path)?> PickSaveAsync(string title, string suggestedName, string extension)
    {
        if (topLevel()?.StorageProvider is not { CanSave: true } sp) return null;
        var f = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title, SuggestedFileName = suggestedName + extension, DefaultExtension = extension.TrimStart('.'),
            SuggestedStartLocation = await StartFolderAsync(sp, SaveFolder),
            FileTypeChoices = [new FilePickerFileType("Сессия Teletome") { Patterns = ["*" + extension] }],
        });
        return f is null ? null : (await f.OpenWriteAsync(), f.TryGetLocalPath());
    }

    public async Task<(Stream Stream, string? Path)?> PickOpenAsync(string title, string extension)
    {
        if (topLevel()?.StorageProvider is not { CanOpen: true } sp) return null;
        var picked = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title, AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Сессия Teletome") { Patterns = ["*" + extension] }],
        });
        return picked.Count == 0 ? null : (await picked[0].OpenReadAsync(), picked[0].TryGetLocalPath());
    }

    public async Task OpenLocalAsync(string path)
    {
        if (topLevel()?.Launcher is { } l && File.Exists(path)) await l.LaunchFileInfoAsync(new FileInfo(path));
    }

    public async Task<Stream?> PickImageAsync()
    {
        if (topLevel()?.StorageProvider is not { CanOpen: true } sp) return null;
        var picked = await sp.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Картинка", AllowMultiple = false, FileTypeFilter = [FilePickerFileTypes.ImageAll] });
        return picked.Count == 0 ? null : await picked[0].OpenReadAsync();
    }

    public async Task OpenFileAsync(Chat chat, MediaFile file)
    {
        if (topLevel()?.Launcher is not { } l || file.Path is not { } path || !chat.Exists(file)) return;
        UnsafeFile.Check(path);
        var local = chat.LocalPath(file);
        if (local is null)
        {
            var dir = Directory.CreateTempSubdirectory("teletome-").FullName;
            local = Path.Combine(dir, Path.GetFileName(path));
            await using var src = chat.OpenMedia(file);
            await using var dst = File.Create(local);
            await src.CopyToAsync(dst);
        }
        await l.LaunchFileInfoAsync(new FileInfo(local));
    }
}

/* Папка без пути на диске (телефон: выбрана через систему, адрес content://). Список файлов собирается при открытии, файлы
   читаются по требованию */
public sealed class StorageFolderExport : IExportStorage
{
    readonly Dictionary<string, IStorageFile> files;

    StorageFolderExport(IStorageFolder root, Dictionary<string, IStorageFile> files, string prefix)
    {
        this.files = files.Where(p => p.Key.StartsWith(prefix, StringComparison.Ordinal)).ToDictionary(p => p.Key[prefix.Length..], p => p.Value);
        DisplayName = root.Name;
        Location = root.Path.ToString();
    }

    public static async Task<StorageFolderExport> OpenAsync(IStorageFolder root)
    {
        var map = new Dictionary<string, IStorageFile>(StringComparer.Ordinal);
        async Task Walk(IStorageFolder f, string prefix, int depth)
        {
            await foreach (var item in f.GetItemsAsync())
            {
                if (item is IStorageFile file) map[prefix + item.Name] = file;
                else if (item is IStorageFolder sub && depth < 4) await Walk(sub, prefix + item.Name + "/", depth + 1);
            }
        }
        await Walk(root, "", 0);
        var roots = map.Keys.Where(k => k == "result.json" || k.EndsWith("/result.json", StringComparison.Ordinal))
            .Select(k => k[..^"result.json".Length]).Distinct().OrderBy(k => k.Length).ToList();
        return new StorageFolderExport(root, map, ExportRoot.Pick(roots, "папке"));
    }

    public string DisplayName { get; }
    public string Location { get; }
    public bool Exists(string path) => files.ContainsKey(path);
    public long? Length(string path) => null;
    public string? LocalPath(string path) => files.TryGetValue(path, out var f) ? f.TryGetLocalPath() : null;

    public Stream OpenRead(string path) =>
        files.TryGetValue(path, out var f) ? f.OpenReadAsync().GetAwaiter().GetResult() : throw new FileNotFoundException(path);

    public void Dispose() { }
}

/* Вложения из чужой выгрузки открываются системой, только если это документ, картинка, видео, звук или архив — «белым»
   списком. Подпись в ленте берётся из file_name и может притворяться «Расписание.pdf», а открывается файл по настоящему
   пути (file) — например .cmd или .pyw; чёрный список всегда что-нибудь пропустит */
public sealed class UnsafeFile(string message) : Exception(message)
{
    static readonly HashSet<string> Safe = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".txt", ".md", ".csv", ".rtf", ".odt", ".ods", ".odp", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".epub", ".djvu", ".fb2",
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".heic", ".tif", ".tiff",
        ".mp4", ".mov", ".mkv", ".webm", ".avi", ".m4v", ".3gp",
        ".mp3", ".ogg", ".oga", ".opus", ".wav", ".flac", ".m4a", ".aac",
        ".zip", ".rar", ".7z", ".tar", ".gz",
    };

    public static bool IsUnsafe(string path) => !Safe.Contains(Path.GetExtension(path));

    public static void Check(string path)
    {
        if (IsUnsafe(path))
            throw new UnsafeFile($"Файл «{Path.GetFileName(path)}» Teletome системой не открывает: это не документ, картинка, видео, звук или архив " +
                                 "(может оказаться программой или сценарием). Если вы доверяете отправителю, откройте папку выгрузки и откройте файл сами");
    }
}
