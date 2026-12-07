using Teletome.Core.Model;

namespace Teletome.Core;

/* Склейка экспортов одного чата в один. Сообщения сводятся по номеру (id): из версий одного сообщения берётся более
   поздняя правка, при равенстве — из экспорта, сделанного позже (по самой поздней дате сообщения в нём); недостающий
   файл дополняется из другого экспорта. Для одного экспорта — просто сборка чата, без сведения */
internal static class ChatMerger
{
    public static Chat Merge(MessageReader mapper, IReadOnlyList<RawExport> raws, IReadOnlyList<IExportStorage> storages)
    {
        var sources = raws.Select((r, i) => new ChatSource(storages[i], storages[i].DisplayName, storages[i].Location,
            r.Messages.Count > 0 ? r.Messages.Min(m => m.Date) : null, r.Messages.Count > 0 ? r.Messages.Max(m => m.Date) : null,
            r.Messages.Count, r.Messages.Count(m => m is MediaMessage { File.IsMissing: true }))).ToList();

        if (raws.Count == 1)
        {
            var one = MessageReader.Order(raws[0].Messages, byIdOnTie: false);
            MessageReader.Link(one);
            return new Chat(raws[0].Name, ChatLoader.ParseKind(raws[0].Type), raws[0].Id, one, mapper.Participants(one), sources,
                MergeSummary.Single(one.Count));
        }

        CheckSameChat(raws, sources);
        // «Выгрузка позже» — по абсолютному времени последнего сообщения, если оно есть (часовые пояса разных компьютеров)
        var stamp = raws.Select(r => r.Messages.Count == 0 ? DateTime.MinValue
            : r.Messages.All(m => m.DateUnix is not null) ? DateTimeOffset.FromUnixTimeSeconds(r.Messages.Max(m => m.DateUnix!.Value)).UtcDateTime
            : r.Messages.Max(m => m.Date)).ToList();

        // Версии каждого сообщения по номеру; порядок появления сохраняется
        var groups = new Dictionary<int, List<Message>>();
        var order = new List<int>();
        foreach (var raw in raws)
            foreach (var m in raw.Messages)
            {
                if (!groups.TryGetValue(m.Id, out var g)) { groups[m.Id] = g = []; order.Add(m.Id); }
                g.Add(m);
            }

        var winners = new List<Message>(order.Count);
        int edited = 0, filled = 0;
        foreach (var id in order)
        {
            var g = groups[id];
            var win = g[0];
            foreach (var other in g.Skip(1)) if (Better(other, win, stamp)) win = other;
            if (g.Count > 1)
            {
                var winEdit = win.Edited ?? DateTime.MinValue;
                if (g.Any(o => !ReferenceEquals(o, win) && (o.Edited ?? DateTime.MinValue) < winEdit)) edited++;
                if (win is MediaMessage media && Complete(media, g, sources)) filled++;
            }
            winners.Add(win);
        }

        var ordered = MessageReader.Order(winners, byIdOnTie: true);
        MessageReader.Link(ordered);

        var latest = Enumerable.Range(0, raws.Count).MaxBy(i => stamp[i]);
        var id0 = raws.Select(r => r.Id).FirstOrDefault(i => i is not null);
        var summary = new MergeSummary(raws.Sum(r => r.Messages.Count), raws.Sum(r => r.Messages.Count) - ordered.Count, edited, filled,
            Overlaps(sources), Gaps(sources, ordered));
        return new Chat(raws[latest].Name, ChatLoader.ParseKind(raws[latest].Type), id0, ordered, mapper.Participants(ordered), sources, summary);
    }

    /* Версия a лучше b: правка позже; при равных — экспорт позже; при равных — тот, что указан раньше */
    static bool Better(Message a, Message b, IReadOnlyList<DateTime> stamp)
    {
        // Абсолютное время правки, если оно есть у обеих версий; иначе — местное, как записано в выгрузке
        if (a.EditedUnix is { } ua && b.EditedUnix is { } ub) { if (ua != ub) return ua > ub; }
        else
        {
            var ea = a.Edited ?? DateTime.MinValue;
            var eb = b.Edited ?? DateTime.MinValue;
            if (ea != eb) return ea > eb;
        }
        return stamp[a.SourceIndex] > stamp[b.SourceIndex];
    }

    /* Файл у выбранной версии не выгружен, а в другом экспорте есть — взять оттуда. Возвращает true, если дополнен сам файл
       (миниатюра дополняется молча) */
    static bool Complete(MediaMessage win, List<Message> versions, IReadOnlyList<ChatSource> sources)
    {
        // «Есть» — не просто путь в JSON, а файл в своём хранилище (папку могли докопировать не целиком)
        bool Present(MediaFile? f) => f is { Path: { } p } && f.Source >= 0 && f.Source < sources.Count && sources[f.Source].Storage.Exists(p);

        var file = win.File;
        var thumb = win.Thumbnail;
        var fileFilled = false;
        foreach (var other in versions.OfType<MediaMessage>())
        {
            if (ReferenceEquals(other, win) || !Compatible(win, other)) continue;
            if (!Present(file) && Present(other.File))
            {
                file = other.File;
                fileFilled = true;
            }
            if (!Present(thumb) && Present(other.Thumbnail)) thumb = other.Thumbnail;
        }
        if (fileFilled || !ReferenceEquals(thumb, win.Thumbnail)) win.ReplaceFiles(file, thumb);
        return fileFilled;
    }

    /* Файл другой версии подходит, только если это то же вложение: тот же вид, имя и размер (когда они известны у обеих).
       Иначе к новой подписи подставился бы старый файл, заменённый при правке */
    static bool Compatible(MediaMessage a, MediaMessage b)
    {
        // Нужен хотя бы один положительный признак (имя или размер известны у обеих и совпадают) и ни одного расхождения;
        // без признаков — не подставляем: лучше честная заглушка, чем чужое вложение под новой подписью
        if (a.MediaKind != b.MediaKind) return false;
        var nameKnown = a.FileName is not null && b.FileName is not null;
        var sizeKnown = a.File.Size is not null && b.File.Size is not null;
        if (nameKnown && a.FileName != b.FileName) return false;
        if (sizeKnown && a.File.Size != b.File.Size) return false;
        return nameKnown || sizeKnown;
    }

    /* Один чат: у обоих номер совпадает, а если у кого-то его нет — совпадают название и вид */
    static void CheckSameChat(IReadOnlyList<RawExport> raws, IReadOnlyList<ChatSource> sources)
    {
        // Номера личных чатов, групп и каналов — из разных пространств: одинаковый номер у канала и личного чата — разные чаты.
        // Внутри семейства вид может меняться (публичный канал стал частным), номер при этом сохраняется
        static string? Family(string? t) => t switch
        {
            "private_channel" or "public_channel" => "channel",
            "private_group" or "private_supergroup" or "public_supergroup" => "group",
            null => null,
            _ => t,
        };
        static bool Same(RawExport a, RawExport b) =>
            a.Id is not null && b.Id is not null
                ? a.Id == b.Id && (Family(a.Type) is not { } fa || Family(b.Type) is not { } fb || fa == fb)
                : a.Name == b.Name && a.Type == b.Type;

        for (var i = 0; i < raws.Count; i++)
            for (var j = i + 1; j < raws.Count; j++)
                if (!Same(raws[i], raws[j]))
                    throw new ExportException("Эти экспорты — не один чат, склеить их нельзя:\n" + string.Join("\n",
                        raws.Select((r, k) => $"  {sources[k].DisplayName} — «{r.Name}»" +
                                              (r.Id is { } id ? $" (id {id})" : r.Type is null ? "" : $" ({r.Type})"))));
    }

    /* Где покрытия двух экспортов пересекаются (период — от первого до последнего сообщения экспорта) */
    static List<SourceOverlap> Overlaps(IReadOnlyList<ChatSource> sources)
    {
        var list = new List<SourceOverlap>();
        for (var i = 0; i < sources.Count; i++)
            for (var j = i + 1; j < sources.Count; j++)
            {
                if (sources[i].First is not { } f1 || sources[i].Last is not { } l1 || sources[j].First is not { } f2 ||
                    sources[j].Last is not { } l2) continue;
                var from = f1 > f2 ? f1 : f2;
                var to = l1 < l2 ? l1 : l2;
                if (from <= to) list.Add(new SourceOverlap(i, j, from, to));
            }
        return list.OrderBy(o => o.From).ToList();
    }

    /* Пропуски — промежутки между покрытиями, которых нет ни в одном экспорте */
    static List<ChatGap> Gaps(IReadOnlyList<ChatSource> sources, IReadOnlyList<Message> ordered)
    {
        var list = new List<ChatGap>();
        var spans = sources.Where(s => s.First is not null).OrderBy(s => s.First).ToList();
        if (spans.Count == 0) return list;
        var end = spans[0].Last!.Value;
        foreach (var s in spans.Skip(1))
        {
            if (s.First!.Value > end)
            {
                var before = LastOnOrBefore(ordered, end);
                if (before >= 0 && before + 1 < ordered.Count) list.Add(new ChatGap(end, s.First.Value, before, before + 1));
            }
            if (s.Last!.Value > end) end = s.Last.Value;
        }
        return list;
    }

    static int LastOnOrBefore(IReadOnlyList<Message> ordered, DateTime t)
    {
        int lo = 0, hi = ordered.Count - 1, found = -1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (ordered[mid].Date <= t) { found = mid; lo = mid + 1; } else hi = mid - 1;
        }
        return found;
    }
}
