namespace Teletome.Core.Model;

/* Вид чата — поле type в result.json */
public enum ChatKind
{
    Unknown,
    Personal,
    Bot,
    Saved,
    PrivateGroup,
    PrivateSupergroup,
    PublicSupergroup,
    PrivateChannel,
    PublicChannel,
}

/* Загруженный чат: сообщения по порядку, участники и указатели. Хранилища (один экспорт или несколько склеенных)
   остаются открытыми — из них читаются файлы медиа; закрывает их тот, кто открыл чат (Dispose) */
public sealed class Chat : IDisposable
{
    internal Chat(string name, ChatKind kind, long? id, IReadOnlyList<Message> messages, IReadOnlyList<Participant> participants,
        IReadOnlyList<ChatSource> sources, MergeSummary merge)
    {
        Name = name;
        Kind = kind;
        Id = id;
        Messages = messages;
        Participants = participants;
        Sources = sources;
        Merge = merge;
        Index = new ChatIndex(this);
    }

    public string Name { get; }
    public ChatKind Kind { get; }
    public long? Id { get; }
    public IReadOnlyList<Message> Messages { get; }

    /* Участники по числу сообщений, от самого активного */
    public IReadOnlyList<Participant> Participants { get; }

    /* Экспорты, из которых собран чат (у одиночного — один) и итог склейки */
    public IReadOnlyList<ChatSource> Sources { get; }
    public MergeSummary Merge { get; }
    public bool IsMerged => Sources.Count > 1;

    /* Хранилище первого экспорта; файлы медиа читать через OpenMedia — они могут лежать в другом источнике */
    public IExportStorage Storage => Sources[0].Storage;

    /* Файл медиа есть и его можно открыть (в том источнике, откуда он взят) */
    public bool Exists(MediaFile file) => file.Path is { } p && SourceOf(file)?.Storage.Exists(p) == true;

    public Stream OpenMedia(MediaFile file) =>
        file.Path is { } p && SourceOf(file) is { } s ? s.Storage.OpenRead(p) : throw new FileNotFoundException(file.MissingReason ?? "файл не выгружен");

    /* Путь к файлу на диске, если он там есть (у архива и у выгруженного файла — null) */
    public string? LocalPath(MediaFile file) => file.Path is { } p ? SourceOf(file)?.Storage.LocalPath(p) : null;

    /* Размер файла на самом деле, а не записанный в выгрузке; null - узнать нельзя (системная папка телефона) */
    public long? SizeOf(MediaFile file) => file.Path is { } p ? SourceOf(file)?.Storage.Length(p) : null;

    ChatSource? SourceOf(MediaFile file) => file.Source >= 0 && file.Source < Sources.Count ? Sources[file.Source] : null;
    public ChatIndex Index { get; }

    public bool IsChannel => Kind is ChatKind.PrivateChannel or ChatKind.PublicChannel;
    public bool IsGroup => Kind is ChatKind.PrivateGroup or ChatKind.PrivateSupergroup or ChatKind.PublicSupergroup;

    public DateTime? First => Messages.Count > 0 ? Messages[0].Date : null;
    public DateTime? Last => Messages.Count > 0 ? Messages[^1].Date : null;

    public string KindTitle => Kind switch
    {
        ChatKind.Personal => "Личный чат",
        ChatKind.Bot => "Чат с ботом",
        ChatKind.Saved => "Избранное",
        ChatKind.PrivateGroup => "Группа",
        ChatKind.PrivateSupergroup => "Частная группа",
        ChatKind.PublicSupergroup => "Публичная группа",
        ChatKind.PrivateChannel => "Частный канал",
        ChatKind.PublicChannel => "Публичный канал",
        _ => "Чат",
    };

    public Message? FindById(int id) => Index.ById(id);

    public void Dispose()
    {
        foreach (var s in Sources) s.Storage.Dispose();
    }
}
