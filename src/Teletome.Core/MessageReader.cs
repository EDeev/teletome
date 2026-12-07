using System.Globalization;
using System.Text.Json;
using Teletome.Core.Model;

namespace Teletome.Core;

/* Одно сообщение result.json → объект модели. Участники собираются по ходу: один объект на from_id */
internal sealed class MessageReader
{
    readonly Dictionary<string, Participant> people = new(StringComparer.Ordinal);

    public Message? Read(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object || Int(e, "id") is not { } id || ReadDate(e, "date", "date_unixtime") is not { } date)
            return null;   // без номера и даты сообщению нет места в ленте
        var type = Str(e, "type");
        var text = ReadText(e);
        var common = new Common(id, date, Long(e, "date_unixtime"), ReadDate(e, "edited", "edited_unixtime"), Long(e, "edited_unixtime"), text, Int(e, "reply_to_message_id"),
            Str(e, "forwarded_from"), Str(e, "via_bot"), Str(e, "author"), ReadReactions(e), ReadButtons(e));

        if (type == "service")
        {
            var actor = Person(Str(e, "actor_id"), Str(e, "actor"));
            return Fill(new ServiceMessage
            {
                Id = id, Date = date, Action = Str(e, "action") ?? "unknown", Actor = actor, Title = Str(e, "title"),
                Members = Strings(e, "members"), PinnedMessageId = Int(e, "message_id"), DurationSeconds = Int(e, "duration_seconds"),
                DiscardReason = Str(e, "discard_reason"), Author = actor,
            }, common);
        }

        var author = Person(Str(e, "from_id"), Str(e, "from"));
        return Fill(Body(e, id, date), common, author);
    }

    /* Особенная часть сообщения: по каким полям понятно, что это (фото, файл, опрос…) */
    static Message Body(JsonElement e, int id, DateTime date)
    {
        if (Str(e, "photo") is { } photo)
            return new MediaMessage
            {
                Id = id, Date = date, MediaKind = MessageKind.Photo, File = MediaFile.From(photo, Long(e, "photo_file_size"))!,
                Width = Int(e, "width"), Height = Int(e, "height"), Spoiler = Bool(e, "media_spoiler"),
            };
        if (Str(e, "file") is { } file)
        {
            var kind = Str(e, "media_type") switch
            {
                "video_file" => MessageKind.Video,
                "video_message" => MessageKind.VideoNote,
                "voice_message" => MessageKind.Voice,
                "audio_file" => MessageKind.Audio,
                "sticker" => MessageKind.Sticker,
                "animation" => MessageKind.Animation,
                _ => MessageKind.File,
            };
            return new MediaMessage
            {
                Id = id, Date = date, MediaKind = kind, File = MediaFile.From(file, Long(e, "file_size"))!,
                Thumbnail = MediaFile.From(Str(e, "thumbnail"), Long(e, "thumbnail_file_size")), FileName = Str(e, "file_name"),
                MimeType = Str(e, "mime_type"), Width = Int(e, "width"), Height = Int(e, "height"),
                DurationSeconds = Int(e, "duration_seconds"), Performer = Str(e, "performer"), Title = Str(e, "title"),
                StickerEmoji = Str(e, "sticker_emoji"), Spoiler = Bool(e, "media_spoiler"),
            };
        }
        if (e.TryGetProperty("poll", out var poll) && poll.ValueKind == JsonValueKind.Object)
            return new PollMessage
            {
                Id = id, Date = date,
                Poll = new Poll(Str(poll, "question") ?? "", Bool(poll, "closed"), Int(poll, "total_voters") ?? 0,
                    poll.TryGetProperty("answers", out var answers) && answers.ValueKind == JsonValueKind.Array
                        ? answers.EnumerateArray().Select(a => new PollAnswer(Str(a, "text") ?? "", Int(a, "voters") ?? 0, Bool(a, "chosen"))).ToList()
                        : []),
            };
        if (e.TryGetProperty("contact_information", out var c) && c.ValueKind == JsonValueKind.Object)
            return new ContactMessage
            {
                Id = id, Date = date, FirstName = Str(c, "first_name"), LastName = Str(c, "last_name"), Phone = Str(c, "phone_number"),
            };
        if (e.TryGetProperty("location_information", out var loc) && loc.ValueKind == JsonValueKind.Object
            && Double(loc, "latitude") is { } lat && Double(loc, "longitude") is { } lon)
            return new LocationMessage
            {
                Id = id, Date = date, Latitude = lat, Longitude = lon, PlaceName = Str(e, "place_name"), Address = Str(e, "address"),
                LivePeriodSeconds = Int(e, "live_location_period_seconds"),
            };
        if (e.TryGetProperty("game_title", out _))
            return new OtherMessage { Id = id, Date = date, OtherKind = MessageKind.Game, Title = Str(e, "game_title") };
        if (e.TryGetProperty("invoice_information", out var inv))
            return new OtherMessage { Id = id, Date = date, OtherKind = MessageKind.Invoice, Title = inv.ValueKind == JsonValueKind.Object ? Str(inv, "title") : null };
        if (e.TryGetProperty("giveaway_information", out _))
            return new OtherMessage { Id = id, Date = date, OtherKind = MessageKind.Giveaway };
        return new TextMessage { Id = id, Date = date };
    }

    sealed record Common(int Id, DateTime Date, long? DateUnix, DateTime? Edited, long? EditedUnix, FormattedText Text, int? ReplyTo, string? Forwarded, string? ViaBot,
        string? Signature, IReadOnlyList<Reaction> Reactions, IReadOnlyList<IReadOnlyList<InlineButton>> Buttons);

    /* Общая часть проставляется после создания: Body не знает об ответах, реакциях и авторе */
    static Message Fill(Message m, Common c, Participant? author = null)
    {
        m.Edited = c.Edited;
        m.EditedUnix = c.EditedUnix;
        m.DateUnix = c.DateUnix;
        m.Text = c.Text;
        m.ReplyToId = c.ReplyTo;
        m.ForwardedFrom = c.Forwarded;
        m.ViaBot = c.ViaBot;
        m.Signature = c.Signature;
        m.Reactions = c.Reactions;
        m.Buttons = c.Buttons;
        if (author is not null) m.Author = author;
        return m;
    }

    /* Участник по идентификатору, а без него — по имени. Имя обновляется: в ленте и списке — последнее. Сообщения
       участнику считает Participants по итоговой ленте: при склейке экспортов повторы не должны считаться дважды */
    Participant? Person(string? id, string? name)
    {
        if (id is null && name is null) return null;
        var key = id ?? "name:" + name;
        if (!people.TryGetValue(key, out var p)) people[key] = p = new Participant(key, name ?? "Удалённый аккаунт");
        else if (name is not null) p.Name = name;
        return p;
    }

    /* Участники итоговой ленты: число сообщений, первое и последнее — по сообщениям, которые в ней остались */
    public IReadOnlyList<Participant> Participants(IReadOnlyList<Message> messages)
    {
        foreach (var p in people.Values) { p.MessageCount = 0; p.First = null; p.Last = null; }
        foreach (var m in messages)
        {
            if (m.IsService || m.Author is not { } p) continue;
            p.MessageCount++;
            if (p.First is null || m.Date < p.First) p.First = m.Date;
            if (p.Last is null || m.Date > p.Last) p.Last = m.Date;
        }
        return people.Values.Where(p => p.MessageCount > 0)
            .OrderByDescending(p => p.MessageCount).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /* Порядок — по времени; при равном времени — как в экспорте (сортировка устойчивая). У склеенного чата — по номеру */
    /* Порядок ленты — по абсолютному времени, если оно есть у всех сообщений (Telegram пишет его всегда), иначе — по
       местному. Для склейки это важно: местное время выгрузок с разных компьютеров идёт в разных часовых поясах */
    public static List<Message> Order(List<Message> messages, bool byIdOnTie)
    {
        var absolute = messages.All(m => m.DateUnix is not null);
        long Key(Message m) => absolute ? m.DateUnix!.Value : m.Date.Ticks;
        return byIdOnTie ? messages.OrderBy(Key).ThenBy(m => m.Id).ToList()
            : messages.Select((m, i) => (m, i)).OrderBy(x => Key(x.m)).ThenBy(x => x.i).Select(x => x.m).ToList();
    }

    /* Номера в ленте и ответы: после того как состав сообщений окончательный */
    public static void Link(IReadOnlyList<Message> ordered)
    {
        var byId = new Dictionary<int, Message>();
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Index = i;
            byId.TryAdd(ordered[i].Id, ordered[i]);
        }
        foreach (var m in ordered)
            if (m.ReplyToId is { } r && byId.TryGetValue(r, out var target)) m.ReplyTo = target;
    }

    // ---- текст ----

    /* Текст — из text_entities (всегда список фрагментов); у старых экспортов его нет — тогда из text: строка или список
       строк и объектов {type, text} */
    static FormattedText ReadText(JsonElement e)
    {
        if (e.TryGetProperty("text_entities", out var ents) && ents.ValueKind == JsonValueKind.Array)
            return new FormattedText(ents.EnumerateArray().Select(Span).Where(s => s.Text.Length > 0).ToList());
        if (!e.TryGetProperty("text", out var t)) return FormattedText.Empty;
        if (t.ValueKind == JsonValueKind.String) return t.GetString() is { Length: > 0 } s ? new FormattedText([new TextSpan(SpanKind.Plain, s)]) : FormattedText.Empty;
        if (t.ValueKind != JsonValueKind.Array) return FormattedText.Empty;
        return new FormattedText(t.EnumerateArray()
            .Select(x => x.ValueKind == JsonValueKind.String ? new TextSpan(SpanKind.Plain, x.GetString() ?? "") : Span(x))
            .Where(s => s.Text.Length > 0).ToList());
    }

    static TextSpan Span(JsonElement x)
    {
        if (x.ValueKind != JsonValueKind.Object) return new TextSpan(SpanKind.Plain, "");
        var text = Str(x, "text") ?? "";
        var kind = Str(x, "type") switch
        {
            "bold" => SpanKind.Bold,
            "italic" => SpanKind.Italic,
            "underline" => SpanKind.Underline,
            "strikethrough" => SpanKind.Strikethrough,
            "spoiler" => SpanKind.Spoiler,
            "code" => SpanKind.Code,
            "pre" => SpanKind.Pre,
            "link" => SpanKind.Link,
            "text_link" => SpanKind.TextLink,
            "mention" => SpanKind.Mention,
            "mention_name" => SpanKind.MentionName,
            "hashtag" => SpanKind.Hashtag,
            "cashtag" => SpanKind.Cashtag,
            "bot_command" => SpanKind.BotCommand,
            "email" => SpanKind.Email,
            "phone" => SpanKind.Phone,
            "bank_card" => SpanKind.BankCard,
            "blockquote" => SpanKind.Blockquote,
            "custom_emoji" => SpanKind.CustomEmoji,
            _ => SpanKind.Plain,
        };
        return new TextSpan(kind, text, Str(x, "href"), Str(x, "language"), Long(x, "user_id"), Str(x, "document_id"));
    }

    static IReadOnlyList<Reaction> ReadReactions(JsonElement e)
    {
        if (!e.TryGetProperty("reactions", out var r) || r.ValueKind != JsonValueKind.Array) return [];
        return r.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object)
            .Select(x => new Reaction(Str(x, "emoji") ?? (Str(x, "type") == "paid" ? "⭐" : "❔"), Int(x, "count") ?? 0, Str(x, "document_id")))
            .Where(x => x.Count > 0).ToList();
    }

    /* inline_bot_buttons — строки кнопок; у кнопки-ссылки адрес в data */
    static IReadOnlyList<IReadOnlyList<InlineButton>> ReadButtons(JsonElement e)
    {
        if (!e.TryGetProperty("inline_bot_buttons", out var rows) || rows.ValueKind != JsonValueKind.Array) return [];
        return rows.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Array)
            .Select(r => (IReadOnlyList<InlineButton>)r.EnumerateArray().Where(b => b.ValueKind == JsonValueKind.Object)
                .Select(b => new InlineButton(Str(b, "text") ?? "", Str(b, "type") == "url" ? Str(b, "data") : null)).ToList())
            .Where(r => r.Count > 0).ToList();
    }

    // ---- поля ----

    static string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static IReadOnlyList<string> Strings(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList() : [];

    static int? Int(JsonElement e, string name) => Long(e, name) is { } l && l is >= int.MinValue and <= int.MaxValue ? (int)l : null;

    static long? Long(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n)) return n;
        if (v.ValueKind == JsonValueKind.String && long.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
        return null;
    }

    static double? Double(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : null;

    static bool Bool(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    /* Время — местное, как показывал Telegram при экспорте (поле date); без него — из Unix-времени в часовом поясе компьютера */
    static DateTime? ReadDate(JsonElement e, string iso, string unix)
    {
        if (Str(e, iso) is { } s && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return DateTime.SpecifyKind(d, DateTimeKind.Unspecified);
        if (Long(e, unix) is { } u) return DateTime.SpecifyKind(DateTimeOffset.FromUnixTimeSeconds(u).LocalDateTime, DateTimeKind.Unspecified);
        return null;
    }
}
