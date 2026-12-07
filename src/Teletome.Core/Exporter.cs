using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Teletome.Core.Model;

namespace Teletome.Core;

/* Выгрузка сообщений: CSV (для таблиц), Markdown (читать и печатать), JSON (для программ). Общая для окна и командной строки */
public static class Exporter
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /* CSV по RFC 4180, разделитель — запятая; поля с запятой, кавычкой или переводом строки — в кавычках. Формулы
       (=, +, -, @ в начале) экранируются апострофом: иначе таблица выполнит их при открытии */
    public static void Csv(TextWriter w, IEnumerable<Message> messages)
    {
        w.WriteLine("id,date,author,kind,text,reply_to,forwarded_from,file,edited");
        foreach (var m in messages)
        {
            var file = m is MediaMessage x ? x.File.Path ?? x.FileName ?? "" : "";
            w.WriteLine(string.Join(',',
                m.Id.ToString(Inv), m.Date.ToString("yyyy-MM-dd HH:mm:ss", Inv), Cell(m.Author?.Name ?? ""), m.Kind.ToString().ToLowerInvariant(),
                Cell(m.IsService ? ((ServiceMessage)m).Description : TextOf(m)), m.ReplyToId?.ToString(Inv) ?? "", Cell(m.ForwardedFrom ?? ""),
                Cell(file), m.Edited?.ToString("yyyy-MM-dd HH:mm:ss", Inv) ?? ""));
        }
    }

    internal static string Cell(string s)
    {
        if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    /* Текст для выгрузки: сам текст, а у медиа без подписи — что это (как в списке чатов) */
    static string TextOf(Message m) => m.Text.IsEmpty ? m.Preview : m.Text.Plain;

    /* outputDir — папка, куда пишется документ: ссылки на файлы выгрузки строятся относительно неё (null — вывод в консоль:
       ссылки от папки выгрузки) */
    public static void Markdown(TextWriter w, Chat chat, IEnumerable<Message> messages, string? outputDir = null)
    {
        w.WriteLine($"# {Escape(chat.Name)}");
        w.WriteLine();
        w.WriteLine($"{chat.KindTitle}. Выгружено из Teletome.");
        DateOnly? day = null;
        foreach (var m in messages)
        {
            if (m.Day != day)
            {
                day = m.Day;
                w.WriteLine();
                w.WriteLine($"## {m.Day.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("ru-RU"))}");
            }
            w.WriteLine();
            if (m is ServiceMessage s) { w.WriteLine($"*{m.Date:HH:mm} — {Escape(s.Description)}*"); continue; }
            var head = $"**{Escape(m.Author?.Name ?? "—")}** · {m.Date:HH:mm} · №{m.Id}";
            if (m.ForwardedFrom is not null) head += $" · переслано от {Escape(m.ForwardedFrom)}";
            if (m.ReplyTo is not null) head += $" · ответ на №{m.ReplyTo.Id}";
            w.WriteLine(head);
            w.WriteLine();
            if (m is MediaMessage media)
                w.WriteLine(media.File.Path is { } path ? MediaLink(chat, media.File, path, outputDir) is { } link ? $"[{Escape(media.Preview.Split(" · ")[0])}]({link})"
                        : $"[{Escape(media.Preview.Split(" · ")[0])}: в архиве выгрузки, {Escape(path)}]"
                    : $"[{Escape(media.KindTitle)}: {media.File.MissingReason}]");
            if (m is PollMessage p)
            {
                w.WriteLine($"Опрос: {Escape(p.Poll.Question)}");
                foreach (var a in p.Poll.Answers) w.WriteLine($"- {Escape(a.Text)} — {a.Voters}");
            }
            if (!m.Text.IsEmpty) w.WriteLine(MarkdownText(m.Text));
        }
    }

    /* Ссылка на файл: относительно папки документа, если файл на диске (из архива — просто путь внутри выгрузки) */
    static string? MediaLink(Chat chat, MediaFile file, string path, string? outputDir)
    {
        // Файл из архива на диске не лежит — ссылку не ставим (иначе она вела бы в никуда)
        if (chat.LocalPath(file) is not { } local) return null;
        if (outputDir is null && file.Source == 0) return Escape(path);
        var relative = Path.GetRelativePath(outputDir ?? Directory.GetCurrentDirectory(), local);
        // Другой диск (Windows) — относительного пути нет: полный адрес file://
        return Path.IsPathRooted(relative) ? new Uri(local).AbsoluteUri : Escape(relative);

        static string Escape(string p) => string.Join('/', p.Replace('\\', '/').Split('/').Select(Uri.EscapeDataString));
    }

    /* Адрес ссылки из чужой выгрузки — только http(s), mailto, tel и tg, и экранированный: иначе «)» в адресе закрыла бы
       ссылку и дописала в документ свою разметку (например, картинку со стороннего сервера) */
    static string? SafeHref(string href)
    {
        if (!Uri.TryCreate(href.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https" or "mailto" or "tel" or "tg")) return null;
        return uri.AbsoluteUri.Replace("(", "%28").Replace(")", "%29").Replace(" ", "%20").Replace("<", "%3C").Replace(">", "%3E").Replace("[", "%5B").Replace("]", "%5D");
    }

    /* Блок кода: ограда длиннее любой серии «`» внутри — чужой текст не закроет её; язык — одно короткое слово */
    static string Fence(string code, string? language)
    {
        var longest = 0;
        for (int i = 0, run = 0; i < code.Length; i++) { run = code[i] == '`' ? run + 1 : 0; longest = Math.Max(longest, run); }
        var fence = new string('`', Math.Max(3, longest + 1));
        var lang = language is { Length: > 0 and <= 20 } l && l.All(c => char.IsLetterOrDigit(c) || c is '+' or '#' or '-' or '.') ? l : "";
        return $"\n{fence}{lang}\n{code}\n{fence}\n";
    }

    static string MarkdownText(FormattedText t)
    {
        var sb = new StringBuilder();
        foreach (var s in t.Spans)
        {
            // Пробелы по краям — снаружи разметки: «**привет **» Markdown не считает жирным
            var raw = s.Kind is SpanKind.Pre or SpanKind.Blockquote ? s.Text : s.Text.Trim();
            if (raw.Length == 0) { sb.Append(s.Text); continue; }
            var lead = s.Text[..s.Text.IndexOf(raw, StringComparison.Ordinal)];
            var trail = s.Text[(lead.Length + raw.Length)..];
            var x = s.Kind is SpanKind.Code or SpanKind.Pre ? raw : Escape(raw);
            // Жёсткий перенос Markdown («  » в конце строки) — везде, кроме блока кода: там пробелы стали бы частью кода
            static string Breaks(string v) => v.Replace("\n", "  \n");
            sb.Append(Breaks(lead));
            sb.Append(s.Kind switch
            {
                SpanKind.Bold => $"**{x}**",
                SpanKind.Italic => $"*{x}*",
                SpanKind.Strikethrough => $"~~{x}~~",
                SpanKind.Code => $"`{x.Replace("`", "\\`")}`",
                SpanKind.Pre => Fence(x, s.Language),
                SpanKind.TextLink when s.Href is not null && SafeHref(s.Href) is { } href => $"[{x}](<{href}>)",
                SpanKind.Blockquote => "> " + x.Replace("\n", "\n> "),
                _ => x,
            } is var piece && s.Kind == SpanKind.Pre ? piece : Breaks(piece));
            sb.Append(Breaks(trail));
        }
        return sb.ToString();
    }

    static string Escape(string s) => s.Replace("\\", "\\\\").Replace("*", "\\*").Replace("_", "\\_").Replace("[", "\\[").Replace("]", "\\]")
        .Replace("`", "\\`").Replace("#", "\\#").Replace("<", "&lt;");

    public static void Json(TextWriter w, Chat chat, IEnumerable<Message> messages)
    {
        var data = new
        {
            name = chat.Name,
            kind = chat.Kind.ToString(),
            messages = messages.Select(m => new
            {
                id = m.Id,
                date = m.Date,
                author = m.Author?.Name,
                authorId = m.Author?.Id,
                kind = m.Kind.ToString().ToLowerInvariant(),
                text = m.IsService ? ((ServiceMessage)m).Description : m.Text.Plain,
                replyTo = m.ReplyToId,
                forwardedFrom = m.ForwardedFrom,
                file = (m as MediaMessage)?.File.Path,
                edited = m.Edited,
            }),
        };
        w.WriteLine(JsonSerializer.Serialize(data, new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        }));
    }
}
