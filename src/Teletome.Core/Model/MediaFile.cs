namespace Teletome.Core.Model;

/* Файл из экспорта: путь относительно папки экспорта или причина, почему его нет. Telegram Desktop вместо пути пишет
   «(File not included. …)» или «(File exceeds maximum size. …)», если файл не выгружен — сообщение при этом остаётся */
public sealed record MediaFile(string? Path, long? Size, string? MissingReason = null)
{
    /* Из какого источника (Chat.Sources) читать файл: при склейке экспортов файл может лежать не там, откуда взято сообщение */
    public int Source { get; init; }

    public bool IsMissing => Path is null;

    public static MediaFile? From(string? value, long? size)
    {
        if (string.IsNullOrEmpty(value)) return null;
        if (value.StartsWith('(')) return new MediaFile(null, size, MissingText(value));
        return new MediaFile(value.Replace('\\', '/'), size);
    }

    /* Причина словами: в интерфейсе вместо английской строки Telegram */
    static string MissingText(string value) =>
        value.Contains("exceeds maximum size", StringComparison.OrdinalIgnoreCase) ? "файл больше предела, заданного при экспорте"
        : value.Contains("not included", StringComparison.OrdinalIgnoreCase) ? "файлы этого типа не выбраны при экспорте"
        : "файл не выгружен";
}
