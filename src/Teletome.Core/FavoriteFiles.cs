using Teletome.Core.Model;

namespace Teletome.Core;

/* Вложения избранного: копия файла и миниатюра в папке программы, чтобы сообщение осталось целым без выгрузки.
   Большие файлы не копируются: сохраняется только описание и миниатюра */
public static class FavoriteFiles
{
    public const long Limit = 50L << 20;

    /* Избранное из сообщения; копирует вложение, поэтому вызывать в фоне. Не скопировалось - сообщение всё равно сохраняется,
       а причина остаётся в Missing */
    public static Favorite Create(Chat chat, Message m, string files, Look? look = null)
    {
        var id = Guid.NewGuid().ToString("N");
        return new Favorite
        {
            Id = id, ChatKey = Library.KeyOf(chat), ChatName = chat.Name, ChatColor = (int)((chat.Id ?? chat.Name.Length) % 7), ChatLook = look,
            MessageId = m.Id, Author = m.Author?.Name ?? chat.Name, AuthorColor = m.Author?.ColorIndex ?? 5, Date = m.Date,
            Text = m.Text.Spans, Added = DateTime.Now, Media = Media(chat, m, Path.Combine(files, "favorites", id)),
        };
    }

    static FavoriteMedia? Media(Chat chat, Message m, string dir)
    {
        if (m is PollMessage p) return new FavoriteMedia(m.Kind, p.Poll.Question, Poll: p.Poll);
        if (m is LocationMessage l) return new FavoriteMedia(m.Kind, l.Preview, Link: l.MapUrl,
            Note: string.Join(" · ", new[] { l.Address == l.Preview ? null : l.Address, FormattableString.Invariant($"{l.Latitude:0.######}, {l.Longitude:0.######}") }.Where(s => !string.IsNullOrEmpty(s))));
        if (m is ContactMessage) return new FavoriteMedia(m.Kind, m.Preview);
        if (m is not MediaMessage x) return null;
        var title = x.FileName ?? (x.Kind is MessageKind.Audio ? x.Title : null) ?? x.KindTitle;
        var media = new FavoriteMedia(x.Kind, title, x.File.Size, Spoiler: x.Spoiler, Missing: x.File.IsMissing ? "файла не было в выгрузке" : null);
        if (x.Thumbnail is { } t) media = media with { Picture = Copy(chat, t, dir, "thumb", out _) };
        if (!x.File.IsMissing)
        {
            var file = Copy(chat, x.File, dir, "file", out var why);
            media = media with { File = file, Missing = why };
            if (x.Kind is MessageKind.Photo or MessageKind.Sticker) media = media with { Picture = file ?? media.Picture };
        }
        return media;
    }

    /* Имя копии своё, из выгрузки берётся только расширение: чужое имя не должно никуда указывать */
    static string? Copy(Chat chat, MediaFile file, string dir, string name, out string? why)
    {
        why = null;
        if (file.Path is not { } path || !chat.Exists(file)) { why = "файла не было в выгрузке"; return null; }
        if (chat.SizeOf(file) is { } known && known > Limit) { why = "файл больше 50 МБ, в избранном только описание"; return null; }
        var ext = new string(Path.GetExtension(path).Where(c => char.IsAsciiLetterOrDigit(c) || c == '.').Take(8).ToArray());
        var target = Path.Combine(dir, name + ext);
        try
        {
            PrivateFiles.CreateDirectory(dir);
            using var from = chat.OpenMedia(file);
            using var to = PrivateFiles.Create(target);
            var buffer = new byte[1 << 16];
            long total = 0;
            for (int n; (n = from.Read(buffer, 0, buffer.Length)) > 0; to.Write(buffer, 0, n))
                if ((total += n) > Limit) { why = "файл больше 50 МБ, в избранном только описание"; break; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ExportException) { why = "файл не скопировался: " + e.Message; }
        if (why is null) return Path.GetFileName(target);
        try { File.Delete(target); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    /* Путь к сохранённому файлу избранного; null - его нет. Имя пришло из файла библиотеки, поэтому берётся только оно само */
    public static string? PathOf(Favorite f, string? name, string files)
    {
        if (string.IsNullOrEmpty(name) || f.Id.Length != 32 || !f.Id.All(char.IsAsciiHexDigit)) return null;
        var path = Path.Combine(files, "favorites", f.Id, Path.GetFileName(name));
        return File.Exists(path) ? path : null;
    }

    /* Отметить время, когда файлы стали не нужны: от него, а не от создания, отсчитывается срок хранения */
    internal static void Touch(IEnumerable<string> looks, IEnumerable<string> favorites, string files)
    {
        var now = DateTime.UtcNow;
        foreach (var path in looks.Select(n => Path.Combine(files, "looks", Path.GetFileName(n))))
            try { if (File.Exists(path)) File.SetLastWriteTimeUtc(path, now); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        foreach (var dir in favorites.Select(id => Path.Combine(files, "favorites", Path.GetFileName(id))))
            try { if (Directory.Exists(dir)) Directory.SetLastWriteTimeUtc(dir, now); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /* Убрать вложения и картинки, на которые больше ничто не ссылается. Сразу при удалении из избранного файлы остаются: его
       можно вернуть кнопкой «Вернуть», в том числе в другом окне. Поэтому трогаем только то, что не нужно больше суток */
    public static void Sweep(Library library, string files)
    {
        var (looks, favorites) = library.Files();
        var old = DateTime.UtcNow.AddDays(-1);
        try
        {
            if (Path.Combine(files, "favorites") is var root && Directory.Exists(root))
                foreach (var dir in Directory.GetDirectories(root))
                    if (!favorites.Contains(Path.GetFileName(dir)) && Directory.GetLastWriteTimeUtc(dir) < old) Directory.Delete(dir, recursive: true);
            if (Path.Combine(files, "looks") is var images && Directory.Exists(images))
                foreach (var f in Directory.GetFiles(images))
                    if (!looks.Contains(Path.GetFileName(f)) && File.GetLastWriteTimeUtc(f) < old) File.Delete(f);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
