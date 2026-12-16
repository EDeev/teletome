using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Teletome.Core.Model;

namespace Teletome.Core;

/* Свой вид чата или папки поверх обычного: номер цвета, имя значка или файл картинки в папке программы */
public sealed record Look(int? Color = null, string? Icon = null, string? Image = null)
{
    [JsonIgnore] public bool IsEmpty => Color is null && Icon is null && Image is null;
}

/* Чат в списке: откуда открывается и что показать в строке, пока он не открыт. Origin - исходные пути, если чат открывается
   из сохранённой копии */
public sealed record ChatEntry
{
    public required string Key { get; init; }
    public required IReadOnlyList<string> Paths { get; init; }
    public required string Name { get; init; }
    public string Kind { get; init; } = "";
    public int Color { get; init; } = 5;
    public DateTime Opened { get; init; }
    public int? AnchorMessageId { get; init; }
    public string Preview { get; init; } = "";
    public DateTime? Last { get; init; }
    public IReadOnlyList<string>? Origin { get; init; }
    public long SavedBytes { get; init; }

    /* Копия чата лежит в папке программы и от исходной папки не зависит */
    [JsonIgnore] public bool IsSaved => Origin is not null;
}

/* Узел списка: чат (Chat) или папка (Folder - её имя, Children - содержимое) */
public sealed class LibraryNode
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ChatEntry? Chat { get; set; }
    public string? Folder { get; set; }
    public bool Expanded { get; set; } = true;
    public bool Pinned { get; set; }
    public Look? Look { get; set; }
    public List<LibraryNode> Children { get; set; } = [];

    [JsonIgnore] public bool IsFolder => Chat is null;
    [JsonIgnore] public int ChatCount => Children.Sum(c => c.IsFolder ? c.ChatCount : 1);
    public bool Contains(string id) => Id == id || Children.Any(c => c.Contains(id));
}

/* Вложение избранного: File и Picture - имена копий в папке этого избранного (FavoriteFiles), их может и не быть. Poll - опрос
   с вариантами и голосами, Link и Note - адрес на карте и координаты у места */
public sealed record FavoriteMedia(MessageKind Kind, string Title, long? Size = null, string? File = null, string? Picture = null, string? Missing = null,
    bool Spoiler = false, Poll? Poll = null, string? Link = null, string? Note = null);

/* Сообщение в избранном. Хранится целиком, чтобы остаться и после удаления чата и его выгрузки */
public sealed record Favorite
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public required string ChatKey { get; init; }
    public required string ChatName { get; init; }
    public int ChatColor { get; init; } = 5;
    public Look? ChatLook { get; init; }
    public required int MessageId { get; init; }
    public string Author { get; init; } = "";
    public int AuthorColor { get; init; } = 5;
    public DateTime Date { get; init; }
    public IReadOnlyList<TextSpan> Text { get; init; } = [];
    public FavoriteMedia? Media { get; init; }
    public DateTime Added { get; init; }

    [JsonIgnore] public string Plain => string.Concat(Text.Select(s => s.Text));
}

public enum DropPlace { Before, After, Into }

/* Список чатов с папками и избранное */
public sealed class Library
{
    public const int CurrentFormat = 1;

    /* Глубже этого папки не вкладываются: столько уровней не помещается и на экране */
    public const int MaxDepth = 20;
    public int Format { get; set; } = CurrentFormat;
    public List<LibraryNode> Nodes { get; set; } = [];
    public List<Favorite> Favorites { get; set; } = [];

    /* Ключ чата: номер и семейство вида (группа может стать публичной и остаться той же); без номера - вид и название */
    public static string KeyOf(Chat chat) => chat.Id is { } id ? $"{Family(chat.Kind)}:{id}" : $"{chat.Kind}:{chat.Name}";

    static string Family(ChatKind k) => k switch
    {
        ChatKind.PrivateChannel or ChatKind.PublicChannel => "channel",
        ChatKind.PrivateGroup or ChatKind.PrivateSupergroup or ChatKind.PublicSupergroup => "group",
        _ => k.ToString().ToLowerInvariant(),
    };

    // ---- дерево ----

    public sealed record Place(LibraryNode Node, List<LibraryNode> List, int Index, LibraryNode? Parent);

    public Place? Find(string id) => Find(n => n.Id == id);
    public Place? FindChat(string key) => Find(n => n.Chat?.Key == key);

    public Place? Find(Func<LibraryNode, bool> match)
    {
        Place? Walk(List<LibraryNode> list, LibraryNode? parent)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (match(list[i])) return new Place(list[i], list, i, parent);
                if (Walk(list[i].Children, list[i]) is { } found) return found;
            }
            return null;
        }
        return Walk(Nodes, null);
    }

    public IEnumerable<(LibraryNode Node, int Depth, LibraryNode? Parent)> All()
    {
        static IEnumerable<(LibraryNode, int, LibraryNode?)> Walk(List<LibraryNode> list, int depth, LibraryNode? parent) =>
            list.SelectMany(n => Walk(n.Children, depth + 1, n).Prepend((n, depth, parent)));
        return Walk(Nodes, 0, null);
    }

    public IEnumerable<ChatEntry> Chats => All().Select(x => x.Node.Chat).OfType<ChatEntry>();

    /* Первое место после закреплённых: туда попадают новые чаты и папки */
    int Top => Nodes.TakeWhile(n => n.Pinned).Count();

    public LibraryNode AddChat(ChatEntry chat)
    {
        if (FindChat(chat.Key) is { } had) { had.Node.Chat = chat; return had.Node; }
        var node = new LibraryNode { Chat = chat };
        Nodes.Insert(Top, node);
        return node;
    }

    public LibraryNode AddFolder(string name, int color, string? parent = null)
    {
        var node = new LibraryNode { Folder = name, Look = new Look(color) };
        if (parent is not null && Find(parent) is { Node.IsFolder: true } p && DepthOf(parent) < MaxDepth) { p.Node.Children.Insert(0, node); p.Node.Expanded = true; }
        else Nodes.Insert(Top, node);
        return node;
    }

    int DepthOf(string id) => All().First(x => x.Node.Id == id).Depth;
    static int Height(LibraryNode n) => n.Children.Count == 0 ? 0 : 1 + n.Children.Max(Height);

    /* Вложенность после переноса не помещается в MaxDepth */
    public bool IsTooDeep(string id, string target, DropPlace place) =>
        Find(id) is { } from && Find(target) is { } to && DepthOf(target) + (place == DropPlace.Into && to.Node.IsFolder ? 1 : 0) + Height(from.Node) > MaxDepth;

    /* Переместить к другому узлу; target null - в конец списка, из папки наружу. false - нельзя (папка внутрь себя самой
       или слишком глубоко) */
    public bool Move(string id, string? target, DropPlace place)
    {
        if (id == target || Find(id) is not { } from) return false;
        if (target is not null && (from.Node.Contains(target) || Find(target) is null || IsTooDeep(id, target, place))) return false;
        from.List.RemoveAt(from.Index);
        if (target is null) { from.Node.Pinned = false; Nodes.Add(from.Node); return true; }
        var to = Find(target)!;
        if (place == DropPlace.Into && to.Node.IsFolder)
        {
            from.Node.Pinned = false;
            to.Node.Children.Add(from.Node);
            to.Node.Expanded = true;
            return true;
        }
        // Закреплённые держатся вместе наверху: рядом с ними закрепляется и перенесённый, а среди остальных открепляется
        from.Node.Pinned = to.Parent is null && to.Node.Pinned;
        to.List.Insert(to.Index + (place == DropPlace.Before ? 0 : 1), from.Node);
        return true;
    }

    public void Pin(string id, bool on)
    {
        if (Find(id) is not { } p) return;
        p.List.RemoveAt(p.Index);
        p.Node.Pinned = on;
        Nodes.Insert(Top, p.Node);
    }

    /* Удалить папку: содержимое встаёт на её место */
    public void Unfold(string id)
    {
        if (Find(id) is not { Node.IsFolder: true } p) return;
        p.List.RemoveAt(p.Index);
        p.List.InsertRange(p.Index, p.Node.Children);
    }

    public void Remove(string id) { if (Find(id) is { } p) p.List.RemoveAt(p.Index); }

    // ---- избранное ----

    /* Картинки вида и вложения избранного, на которые есть ссылки: имена файлов в looks и папок в favorites */
    internal (HashSet<string> Looks, HashSet<string> Favorites) Files() =>
        (All().Select(x => x.Node.Look?.Image).Concat(Favorites.Select(f => f.ChatLook?.Image)).OfType<string>().ToHashSet(), Favorites.Select(f => f.Id).ToHashSet());

    public Favorite? FavoriteOf(string chatKey, int messageId) => Favorites.FirstOrDefault(f => f.ChatKey == chatKey && f.MessageId == messageId);

    /* Файл могли поправить руками: повторы номеров, папка без имени, узел без содержания не должны ломать список */
    internal void Repair()
    {
        Nodes ??= [];
        Favorites = (Favorites ?? []).Where(f => f is { ChatKey: not null, Text: not null }).DistinctBy(f => (f.ChatKey, f.MessageId)).ToList();
        var ids = new HashSet<string>();
        var chats = new HashSet<string>();
        bool IsGood(LibraryNode? n) => n is not null && (n.Chat is not null || n.Folder is not null)
            && (n.Chat is not { } c || c.Key is not null && c.Paths is { Count: > 0 } && c.Name is not null && chats.Add(c.Key));
        void Clean(List<LibraryNode> list, int depth)
        {
            list.RemoveAll(n => !IsGood(n));
            for (var i = 0; i < list.Count; i++)
            {
                var n = list[i];
                if (string.IsNullOrEmpty(n.Id) || !ids.Add(n.Id)) ids.Add(n.Id = Guid.NewGuid().ToString("N"));
                n.Children ??= [];
                if (n.Chat is null && depth < MaxDepth) { Clean(n.Children, depth + 1); continue; }
                // Глубже некуда (или вложено в чат): содержимое не выбрасывается, а встаёт следом
                var lifted = n.Children;
                n.Children = [];
                lifted.RemoveAll(x => !IsGood(x));
                list.InsertRange(i + 1, lifted);
            }
        }
        Clean(Nodes, 0);
        // закреплённые - наверху, и только в корне
        foreach (var (n, depth, _) in All()) if (depth > 0) n.Pinned = false;
        Nodes = [.. Nodes.Where(n => n.Pinned), .. Nodes.Where(n => !n.Pinned)];
    }
}

/* Файл библиотеки. Каждая правка - под замком: файл перечитывается, если его успело изменить другое окно Teletome, правка
   накладывается на свежее и записывается через временный файл. Так окна не затирают друг другу папки и избранное */
public sealed class LibraryStore(string directory)
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, MaxDepth = 256, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Converters = { new JsonStringEnumConverter() },
    };

    public string FilePath => Path.Combine(directory, "library.json");

    /* Папка для картинок вида и вложений избранного */
    public string FilesPath => Path.Combine(directory, "library");

    public Library Current { get; private set; } = new();

    /* Что пошло не так с файлом. Пока не null, неизвестно, все ли чаты и избранное на месте */
    public string? Problem { get; private set { field = value; isNew = value is not null; } }
    bool isNew;

    /* Та же причина, но только один раз: показать человеку */
    public string? TakeProblem() { if (!isNew) return null; isNew = false; return Problem; }

    (DateTime Time, long Length) stamp;
    bool readOnly;      // файл от более новой версии или не читается: показываем что поняли, но не перезаписываем

    (DateTime, long) Stamp() => new FileInfo(FilePath) is { Exists: true } f ? (f.LastWriteTimeUtc, f.Length) : default;

    /* Первое чтение. Файла ещё нет - собирается из прежних недавних (first) */
    public Library Load(Func<Library>? first = null)
    {
        // Вложения избранного могли появиться с обычными правами - закрываем всю папку разом
        try { if (!OperatingSystem.IsWindows() && Directory.Exists(FilesPath)) File.SetUnixFileMode(FilesPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (!File.Exists(FilePath))
        {
            Current = first?.Invoke() ?? new Library();
            Current.Repair();
            if (Current.Nodes.Count > 0) try { Update(_ => { }); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Problem = "Список чатов не сохранился: " + e.Message; }
            return Current;
        }
        try { Current = Read(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Current = new Library();
            if (e is JsonException)
                try
                {
                    // Пока ждали замок, файл могло исправить другое окно - поэтому читаем ещё раз
                    using var gate = Lock();
                    try { Current = Read(); }
                    catch (JsonException) { SetAside("Список чатов повреждён и начат заново"); }
                    return Current;
                }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException) { e = x; }
            readOnly = true;
            Problem = $"Список чатов не прочитался ({e.Message}). Изменения в этот раз не сохранятся";
        }
        return Current;
    }

    /* Повреждённый файл не затираем: откладываем рядом, из него ещё можно достать избранное. Вызывать под замком */
    void SetAside(string what)
    {
        var name = $"library-повреждён-{DateTime.Now:yyyy-MM-dd-HHmmss}";
        var aside = Path.Combine(directory, name + ".json");
        for (var i = 2; File.Exists(aside); i++) aside = Path.Combine(directory, $"{name}-{i}.json");
        try { File.Move(FilePath, aside); Problem = $"{what}. Прежний файл: {aside}"; }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { readOnly = true; Problem = $"Файл списка чатов повреждён, отложить его не удалось ({x.Message}). Изменения в этот раз не сохранятся"; }
    }

    Library Read()
    {
        var at = Stamp();
        byte[] bytes;
        using (var s = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { bytes = new byte[s.Length]; s.ReadExactly(bytes); }
        if (bytes is [0xEF, 0xBB, 0xBF, ..]) bytes = bytes[3..];     // так сохраняет Блокнот
        // Номер формата смотрим отдельно: в более новом файле может быть то, чего эта версия не разберёт, но он не повреждён
        var newer = FormatOf(bytes) > Library.CurrentFormat;
        Library lib;
        try { lib = JsonSerializer.Deserialize<Library>(bytes, Json) ?? throw new JsonException("пустой файл"); }
        catch (JsonException) when (newer) { lib = new Library(); }
        lib.Repair();
        if (newer) { readOnly = true; Problem = "Список чатов сохранён более новой версией Teletome. Изменения в этой версии не сохранятся"; }
        stamp = at;
        return lib;
    }

    static int FormatOf(byte[] json)
    {
        var r = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = int.MaxValue });
        if (!r.Read() || r.TokenType != JsonTokenType.StartObject) throw new JsonException("не список чатов");
        while (r.Read() && r.TokenType == JsonTokenType.PropertyName)
        {
            var found = r.ValueTextEquals(nameof(Library.Format));
            r.Read();
            if (found) return r.TokenType == JsonTokenType.Number && r.TryGetInt32(out var n) ? n : throw new JsonException("непонятный номер формата");
            r.Skip();
        }
        return Library.CurrentFormat;
    }

    /* Другое окно изменило файл - перечитать; true, если что-то новое */
    public bool Refresh()
    {
        if (readOnly || Stamp() == stamp) return false;
        try { Current = Read(); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return false; }   // пишут прямо сейчас - прочитаем в следующий раз
    }

    /* Изменить библиотеку и сохранить. Не записалось - правка остаётся в памяти, а причина уходит вызвавшему. false - файл
       только для чтения, правка осталась в памяти. after - то, что нельзя делать, пока список не записан (снять отметку
       с копии): выполняется под тем же замком и только после удачной записи */
    public bool Update(Action<Library> change, Action<Library>? after = null)
    {
        var applied = false;
        void Apply()
        {
            applied = true;
            var before = Current.Files();
            change(Current);
            var after = Current.Files();
            // Убранное можно вернуть кнопкой «Вернуть»: срок хранения файлов идёт с этой минуты
            before.Looks.ExceptWith(after.Looks);
            before.Favorites.ExceptWith(after.Favorites);
            FavoriteFiles.Touch(before.Looks, before.Favorites, FilesPath);
        }
        if (readOnly) { Apply(); return false; }
        var tmp = FilePath + $".{Environment.ProcessId}.tmp";
        try
        {
            PrivateFiles.CreateDirectory(directory);
            using var gate = Lock();
            // Чужая порча: своё в памяти целое, оно и запишется, а испорченный файл отложится рядом
            if (File.Exists(FilePath) && Stamp() != stamp) try { Current = Read(); } catch (JsonException) { SetAside("Файл списка чатов оказался повреждён и записан заново"); }
            Apply();
            if (readOnly) return false;       // пока окно было открыто, файл записала более новая версия
            using (var s = PrivateFiles.Create(tmp)) { JsonSerializer.Serialize(s, Current, Json); s.Flush(flushToDisk: true); }
            File.Move(tmp, FilePath, overwrite: true);
            stamp = Stamp();
            after?.Invoke(Current);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!applied) Apply();
            try { File.Delete(tmp); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    FileStream Lock()
    {
        for (var i = 0; ; i++)
        {
            try { return new FileStream(Path.Combine(directory, "library.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1); }
            catch (IOException) when (i < 50) { Thread.Sleep(20); }
        }
    }
}
