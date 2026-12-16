using System.Text.Json;

namespace Teletome.Core;

/* Файлы, из которых состоит выгрузка чата: result.json и всё, на что он ссылается (фото, видео, документы, миниатюры,
   стикеры, файлы реакций). Нужны, чтобы скопировать чат, не забирая постороннего из той же папки */
public static class ExportFiles
{
    static readonly HashSet<string> Names = ["photo", "file", "thumbnail", "document_id", "contact_vcard"];

    public static IReadOnlyList<string> Of(IExportStorage storage)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        using (var stream = storage.OpenRead("result.json"))
        {
            var buffer = new byte[1 << 20];
            int filled = 0;
            var first = true;
            var state = new JsonReaderState(new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, MaxDepth = 256 });
            var wanted = false;
            while (true)
            {
                if (filled == buffer.Length) Array.Resize(ref buffer, buffer.Length * 2);
                var n = stream.Read(buffer, filled, buffer.Length - filled);
                filled += n;
                if (first && filled < 3 && n > 0) continue;
                var start = first && filled >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF ? 3 : 0;
                first = false;
                int used;
                try { used = start + Read(buffer.AsSpan(start, filled - start), n == 0, ref state, ref wanted, found); }
                catch (JsonException e) { throw new ExportException($"result.json повреждён: {e.Message}", e); }
                Buffer.BlockCopy(buffer, used, buffer, 0, filled - used);
                filled -= used;
                if (n == 0) break;
            }
        }
        return [.. found.Select(f => f.Replace('\\', '/')).Distinct().Where(f => !f.StartsWith('(') && storage.Exists(f)).Order(StringComparer.Ordinal), "result.json"];
    }

    static int Read(ReadOnlySpan<byte> data, bool final, ref JsonReaderState state, ref bool wanted, HashSet<string> found)
    {
        var r = new Utf8JsonReader(data, final, state);
        while (r.Read())
        {
            if (r.TokenType == JsonTokenType.PropertyName) wanted = Names.Contains(r.GetString()!);
            else
            {
                if (wanted && r.TokenType == JsonTokenType.String && r.GetString() is { Length: > 0 } v) found.Add(v);
                wanted = false;
            }
        }
        state = r.CurrentState;
        return (int)r.BytesConsumed;
    }
}
