using System.Buffers;
using System.Text.Json;
using Teletome.Core.Model;

namespace Teletome.Core;

/* Ход загрузки: прочитано байт из result.json и сообщений разобрано */
public sealed record LoadProgress(long BytesRead, long? BytesTotal, int Messages)
{
    public double? Fraction => BytesTotal is > 0 ? Math.Clamp((double)BytesRead / BytesTotal.Value, 0, 1) : null;
}

/* Загрузка чата из экспорта Telegram Desktop (result.json). Файл читается потоком: в памяти — модель сообщений, а не
   весь JSON (у больших каналов он в сотни мегабайт). Незнакомые поля пропускаются — формат меняется от версии к версии */
public sealed class ChatLoader
{
    const string ResultJson = "result.json";

    /* Ход загрузки — примерно раз в 500 сообщений и в конце */
    public event EventHandler<LoadProgress>? ProgressChanged;

    /* Ход распаковки архива .7z: только в первый раз, потом он открывается из папки программы */
    public event EventHandler<UnpackProgress>? Unpacking;

    /* Открыть экспорт по пути: папка экспорта, папка, внутри которой он лежит (так распаковываются архивы
       преподавателя), сам result.json, архив .zip или .7z. Архив .7z в первый раз распаковывается целиком (до минуты на
       сотнях мегабайт), поэтому из окна вызывать в фоне */
    public static IExportStorage OpenStorage(string path, IProgress<UnpackProgress>? progress = null, CancellationToken ct = default)
    {
        // Любой путь внутри распакованной копии - это она: где в ней выгрузка, записано в описании, и пока чат открыт, копию не удалить
        if ((ArchiveCache.Default.Owner(path) ?? ArchiveCache.Saved.Owner(path)) is { } copy) return new UnpackedStorage(copy, null);
        if (ArchiveCache.IsArchive(path) && !Directory.Exists(path))
            return new UnpackedStorage(ArchiveCache.Default.Unpack(path, progress, ct), path);
        if (File.Exists(path))
        {
            if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return ZipStorage.Open(path);
            if (Path.GetFileName(path).Equals(ResultJson, StringComparison.OrdinalIgnoreCase))
                return new FolderStorage(Path.GetDirectoryName(Path.GetFullPath(path))!);
            throw new ExportException($"Это не экспорт Telegram: {Path.GetFileName(path)} — нужна папка экспорта, result.json, архив .zip или .7z");
        }
        if (!Directory.Exists(path)) throw new ExportException($"Нет такой папки или файла: {path}");
        return new FolderStorage(FindExportFolder(path));
    }

    /* Можно ли открыть этот путь сейчас: папка или файл на месте, либо архив .7z убрали, но он уже распакован */
    public static bool CanOpen(string path) =>
        File.Exists(path) || Directory.Exists(path) || ArchiveCache.IsArchive(path) && ArchiveCache.Default.EntriesFor(path).Count > 0;

    /* Папка с result.json: сама папка или вложенная не глубже двух уровней (если таких несколько — просим выбрать точнее) */
    public static string FindExportFolder(string folder)
    {
        if (File.Exists(Path.Combine(folder, ResultJson))) return Path.GetFullPath(folder);
        var found = new List<string>();
        try
        {
            foreach (var d1 in Directory.EnumerateDirectories(folder))
            {
                if (File.Exists(Path.Combine(d1, ResultJson))) { found.Add(d1); continue; }
                foreach (var d2 in Directory.EnumerateDirectories(d1))
                    if (File.Exists(Path.Combine(d2, ResultJson))) found.Add(d2);
            }
        }
        catch (UnauthorizedAccessException) { }
        return found.Count switch
        {
            1 => Path.GetFullPath(found[0]),
            0 => throw new ExportException("В папке нет result.json. Нужен экспорт Telegram Desktop в формате JSON или «HTML и JSON» " +
                                           "(экспорт только в HTML Teletome пока не читает)"),
            _ => throw new ExportException("В папке несколько экспортов — выберите один из них:\n  " +
                                           string.Join("\n  ", found.Select(Path.GetFileName).Order())),
        };
    }

    /* Progress<T> отдаёт значения через очередь потоков и может поменять их местами - здесь вызов сразу */
    sealed class Relay(Action<UnpackProgress> report) : IProgress<UnpackProgress> { public void Report(UnpackProgress value) => report(value); }

    public static Task<Chat> LoadAsync(string path, CancellationToken ct = default) => new ChatLoader().LoadFromAsync(path, ct);

    public async Task<Chat> LoadFromAsync(string path, CancellationToken ct = default) => await LoadManyFromAsync([path], ct).ConfigureAwait(false);

    /* Несколько экспортов одного чата (папки, архивы) — как один чат. Повторы сообщений убираются, правки и недостающие
       файлы подхватываются из другого экспорта; разные чаты — ExportException */
    public static Task<Chat> LoadManyAsync(IEnumerable<string> paths, CancellationToken ct = default) =>
        new ChatLoader().LoadManyFromAsync(paths, ct);

    public async Task<Chat> LoadManyFromAsync(IEnumerable<string> paths, CancellationToken ct = default)
    {
        var storages = new List<IExportStorage>();
        try
        {
            var progress = new Relay(p => Unpacking?.Invoke(this, p));
            foreach (var path in paths) storages.Add(await Task.Run(() => OpenStorage(path, progress, ct), ct).ConfigureAwait(false));
            return await LoadManyAsync(storages, ct).ConfigureAwait(false);
        }
        catch
        {
            foreach (var s in storages) s.Dispose();
            throw;
        }
    }

    /* Чат из хранилища. Хранилище переходит чату: закрывается вместе с ним */
    public Task<Chat> LoadAsync(IExportStorage storage, CancellationToken ct = default) => LoadManyAsync([storage], ct);

    /* Чат из нескольких хранилищ (на телефоне — выбранные папки и архивы). Хранилища переходят чату. Ход загрузки —
       общий по всем файлам */
    public async Task<Chat> LoadManyAsync(IEnumerable<IExportStorage> storages, CancellationToken ct = default)
    {
        var list = storages.ToList();
        if (list.Count == 0) throw new ExportException("Не выбрано ни одного экспорта");
        foreach (var s in list)
            if (!s.Exists(ResultJson)) throw new ExportException($"В экспорте «{s.DisplayName}» нет result.json");
        var total = list.Sum(s => s.Length(ResultJson) ?? 0);
        var mapper = new MessageReader();
        var raws = new List<RawExport>();
        long baseBytes = 0;
        var baseMessages = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var raw = await ReadAsync(list[i], i, mapper, baseBytes, total, baseMessages, ct).ConfigureAwait(false);
            raws.Add(raw);
            baseBytes += list[i].Length(ResultJson) ?? 0;
            baseMessages += raw.Messages.Count;
        }
        var chat = ChatMerger.Merge(mapper, raws, list);
        ProgressChanged?.Invoke(this, new LoadProgress(total, total, chat.Messages.Count));
        return chat;
    }

    async Task<RawExport> ReadAsync(IExportStorage storage, int sourceIndex, MessageReader mapper, long baseBytes, long total, int baseMessages,
        CancellationToken ct)
    {
        var ctx = new ParseContext(sourceIndex, mapper);
        await using var stream = storage.OpenRead(ResultJson);
        var buffer = ArrayPool<byte>.Shared.Rent(1 << 20);
        long read = 0;
        try
        {
            var state = new JsonReaderState(new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, MaxDepth = 256 });
            int filled = 0, reported = 0;
            var bomChecked = false;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                if (filled == buffer.Length) buffer = Grow(buffer, filled);
                var n = await stream.ReadAsync(buffer.AsMemory(filled), ct).ConfigureAwait(false);
                read += n;
                filled += n;
                var final = n == 0;
                var start = 0;
                // Метку BOM узнаём по трём первым байтам: пока их меньше (поток отдал байт-два), разбор не начинаем
                if (!bomChecked && filled < 3 && !final) continue;
                if (!bomChecked)
                {
                    if (filled >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF) start = 3;
                    bomChecked = true;
                }
                int consumed;
                try { consumed = start + Process(buffer.AsSpan(start, filled - start), final, ref state, ctx); }
                catch (JsonException e) { throw new ExportException($"result.json повреждён: {e.Message}", e); }
                Buffer.BlockCopy(buffer, consumed, buffer, 0, filled - consumed);
                filled -= consumed;
                if (ctx.Messages.Count - reported >= 500)
                {
                    reported = ctx.Messages.Count;
                    ProgressChanged?.Invoke(this, new LoadProgress(baseBytes + read - filled, total, baseMessages + reported));
                }
                if (final) break;
            }
            if (ctx.Stage != Stage.Done) throw new ExportException("result.json обрывается — файл не докопирован или повреждён");
            if (ctx.Name is null && ctx.Messages.Count == 0) throw new ExportException("В result.json нет чата — возможно, это экспорт всего аккаунта");
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
        return new RawExport(ctx.Name ?? storage.DisplayName, ctx.Type, ctx.Id, ctx.Messages);
    }

    static byte[] Grow(byte[] buffer, int filled)
    {
        var bigger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
        Buffer.BlockCopy(buffer, 0, bigger, 0, filled);
        ArrayPool<byte>.Shared.Return(buffer);
        return bigger;
    }

    internal static ChatKind ParseKind(string? t) => t switch
    {
        "personal_chat" => ChatKind.Personal,
        "bot_chat" => ChatKind.Bot,
        "saved_messages" => ChatKind.Saved,
        "private_group" => ChatKind.PrivateGroup,
        "private_supergroup" => ChatKind.PrivateSupergroup,
        "public_supergroup" => ChatKind.PublicSupergroup,
        "private_channel" => ChatKind.PrivateChannel,
        "public_channel" => ChatKind.PublicChannel,
        _ => ChatKind.Unknown,
    };

    enum Stage { Start, Root, Messages, Done }

    /* Разбирает столько, сколько целиком поместилось в буфер; возвращает, сколько байт можно выбросить. Каждое сообщение
       выделяется целиком (TrySkip) и разбирается отдельно — недочитанный хвост ждёт следующей порции */
    static int Process(ReadOnlySpan<byte> data, bool final, ref JsonReaderState state, ParseContext ctx)
    {
        var reader = new Utf8JsonReader(data, final, state);
        var consumed = 0L;
        var saved = state;
        while (ctx.Stage != Stage.Done)
        {
            switch (ctx.Stage)
            {
                case Stage.Start:
                    if (!reader.Read()) goto done;
                    if (reader.TokenType != JsonTokenType.StartObject) throw new ExportException("result.json — не объект JSON");
                    ctx.Stage = Stage.Root;
                    break;
                case Stage.Root:
                {
                    var before = reader;
                    if (!reader.Read()) goto done;
                    if (reader.TokenType == JsonTokenType.EndObject) { ctx.Stage = Stage.Done; break; }
                    var name = reader.GetString();
                    if (!reader.Read()) { reader = before; goto done; }
                    if (name == "messages")
                    {
                        if (reader.TokenType != JsonTokenType.StartArray) throw new ExportException("messages в result.json — не список");
                        ctx.Stage = Stage.Messages;
                        break;
                    }
                    if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
                    {
                        if (!reader.TrySkip()) { reader = before; goto done; }
                        break;
                    }
                    ctx.SetRoot(name, ref reader);
                    break;
                }
                case Stage.Messages:
                {
                    var before = reader;
                    if (!reader.Read()) goto done;
                    if (reader.TokenType == JsonTokenType.EndArray) { ctx.Stage = Stage.Root; break; }
                    var start = reader.TokenStartIndex;
                    if (!reader.TrySkip()) { reader = before; goto done; }
                    var slice = data.Slice((int)start, (int)(reader.BytesConsumed - start));
                    var one = new Utf8JsonReader(slice);
                    using (var doc = JsonDocument.ParseValue(ref one))
                        ctx.Add(doc.RootElement);
                    break;
                }
            }
            consumed = reader.BytesConsumed;
            saved = reader.CurrentState;
        }
        consumed = reader.BytesConsumed;
        saved = reader.CurrentState;
    done:
        state = saved;
        return (int)consumed;
    }

    sealed class ParseContext(int sourceIndex, MessageReader mapper)
    {
        public Stage Stage = Stage.Start;
        public string? Name;
        public string? Type;
        public long? Id;
        public readonly List<Message> Messages = [];

        public void SetRoot(string? name, ref Utf8JsonReader reader)
        {
            switch (name)
            {
                case "name" when reader.TokenType == JsonTokenType.String: Name = reader.GetString(); break;
                case "type" when reader.TokenType == JsonTokenType.String: Type = reader.GetString(); break;
                case "id" when reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var id): Id = id; break;
            }
        }

        public void Add(JsonElement e)
        {
            if (mapper.Read(e) is not { } m) return;
            m.SourceIndex = sourceIndex;
            if (m is MediaMessage media) media.SetSource(sourceIndex);
            Messages.Add(m);
        }
    }
}

/* Один разобранный result.json до склейки */
internal sealed record RawExport(string Name, string? Type, long? Id, List<Message> Messages);
