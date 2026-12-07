using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Teletome.Core;

/* Закладка: сообщение и необязательная заметка */
public sealed record Bookmark(int MessageId, string? Note = null, DateTime? Added = null);

/* Поиск, как он был открыт */
/* Kind — вид сообщений кнопкой под строкой поиска (photo, video, file, voice, link, poll); в старых сессиях его нет — любые */
public sealed record SessionSearch(string Text = "", bool Regex = false, string? AuthorId = null, DateOnly? Since = null, DateOnly? Until = null, string? Kind = null);

/* Сессия Teletome (.teletome): какой чат открыт (пути ко всем его экспортам), где остановились, поиск, «кто я», вкладка
   «Информации», статистика, закладки. Требование курса — сохранить состояние приложения в файл и загрузить обратно.
   Сам чат в файл не кладётся: только пути — экспорт может весить гигабайты */
public sealed record Session
{
    public const string Extension = ".teletome";
    public const int CurrentFormat = 1;

    public int Format { get; init; } = CurrentFormat;
    public string App { get; init; } = "Teletome";
    public DateTime Saved { get; init; } = DateTime.Now;
    public required IReadOnlyList<string> Paths { get; init; }
    public long? ChatId { get; init; }
    public string? ChatName { get; init; }
    public int? AnchorMessageId { get; init; }
    public string? MeId { get; init; }
    public SessionSearch? Search { get; init; }
    public int InfoTab { get; init; }
    public bool StatsOpen { get; init; }
    public IReadOnlyList<Bookmark> Bookmarks { get; init; } = [];
}

/* Не удалось прочитать сессию: понятная причина */
public sealed class SessionException(string message, Exception? inner = null) : Exception(message, inner);

public static class SessionFile
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /* Запись — во временный файл рядом и замена: оборванная запись не портит прежнюю сессию */
    public static void Save(string file, Session session)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        var tmp = Path.Combine(dir, $".{Path.GetFileName(file)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(session, Json));
            File.Move(tmp, file, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    public static void Write(Stream stream, Session session) => JsonSerializer.Serialize(stream, session, Json);

    public static Session Load(string file)
    {
        try
        {
            using var s = File.OpenRead(file);
            return Read(s);
        }
        catch (IOException e) { throw new SessionException($"Не удалось прочитать сессию: {e.Message}", e); }
        catch (UnauthorizedAccessException e) { throw new SessionException($"Нет доступа к файлу сессии: {e.Message}", e); }
    }

    /* Проверка: формат, обязательные пути, разумные значения. Пути относительные считаются от папки файла сессии
       (так сессию можно переносить вместе с экспортами) — это делает Resolve */
    public static Session Read(Stream stream)
    {
        Session? s;
        try { s = JsonSerializer.Deserialize<Session>(stream, Json); }
        catch (JsonException e) { throw new SessionException($"Это не файл сессии Teletome или он повреждён: {e.Message}", e); }
        if (s is null) throw new SessionException("Файл сессии пуст");
        if (s.App != "Teletome") throw new SessionException("Это не файл сессии Teletome");
        if (s.Format > Session.CurrentFormat) throw new SessionException($"Сессия сохранена более новой версией Teletome (формат {s.Format}) — обновите приложение");
        if (s.Paths is not { Count: > 0 } || s.Paths.Any(string.IsNullOrWhiteSpace)) throw new SessionException("В сессии нет пути к экспорту");
        // В сессии — только выгрузки: ссылка на другую сессию (или на саму себя) зациклила бы открытие
        if (s.Paths.Any(p => p.EndsWith(Session.Extension, StringComparison.OrdinalIgnoreCase)))
            throw new SessionException("В сессии вместо выгрузки указан другой файл сессии — так открыть нельзя");
        if (s.InfoTab is < 0 or > 16) s = s with { InfoTab = 0 };
        return s with { Bookmarks = s.Bookmarks.Where(b => b.MessageId > 0).DistinctBy(b => b.MessageId).ToList() };
    }

    /* Пути сессии — абсолютные; относительные — от папки, где лежит сам файл сессии */
    public static IReadOnlyList<string> Resolve(Session s, string sessionFile)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(sessionFile))!;
        return s.Paths.Select(p => Path.IsPathRooted(p) || p.Contains("://", StringComparison.Ordinal) ? p : Path.GetFullPath(Path.Combine(dir, p))).ToList();
    }
}
