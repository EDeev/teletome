using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Teletome.App.Services;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.ViewModels;

/* Открытый чат: лента, шапка, поиск, переход к дате, шкала по неделям, панель «Информация». Лента строится один раз при
   открытии (десятки тысяч строк — дёшево: картинки грузятся только у видимых пузырей) */
public sealed partial class ChatViewModel : ViewModelBase, IDisposable
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly Dictionary<int, int> rowOfMessage = new();   // Message.Index → строка ленты
    readonly List<int> history = [];                     // переходы для «назад» (Alt+←)
    CancellationTokenSource? searchCts;

    public ChatViewModel(Chat chat, AppSettings settings, ImageCache images, IPlatform platform, string? meId = null, Player? player = null)
    {
        Player = player ?? new Player();
        Player.PropertyChanged += OnPlayer;
        Chat = chat;
        Settings = settings;
        Images = images;
        Platform = platform;
        Me = meId is null ? null : chat.Participants.FirstOrDefault(p => p.Id == meId);
        Feed = new ObservableCollection<FeedItem>(BuildFeed());
        Weeks = BuildWeeks();
        Info = new InfoViewModel(this);
        Search = new SearchViewModel(this);
        Search.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(SearchViewModel.IsOpen)) OnPropertyChanged(nameof(ShowPinned)); };
        Calendar = new CalendarViewModel(this);
    }

    public Chat Chat { get; }
    public Player Player { get; }
    public AppSettings Settings { get; }
    public ImageCache Images { get; }
    public IPlatform Platform { get; }
    public Participant? Me { get; private set; }
    public ObservableCollection<FeedItem> Feed { get; }
    public InfoViewModel Info { get; }
    public SearchViewModel Search { get; }
    public CalendarViewModel Calendar { get; }

    public string Title => Chat.Name;
    public Avatar Avatar => new(new Participant(Chat.Id?.ToString(CultureInfo.InvariantCulture) ?? Chat.Name, Chat.Name).Initials,
        (int)((Chat.Id ?? Chat.Name.Length) % 7));

    public string Subtitle
    {
        get
        {
            var parts = new List<string> { Chat.KindTitle.ToLower(Ru) };
            if (!Chat.IsChannel && Chat.Participants.Count > 0) parts.Add(Plural.Members(Chat.Participants.Count));
            parts.Add(Plural.Messages(Chat.Messages.Count(m => !m.IsService)));
            return string.Join(" · ", parts);
        }
    }

    /* Ключ чата для настроек («кто я», недавние): идентификатор из экспорта, а без него — название */
    public string Key => Chat.Id?.ToString(CultureInfo.InvariantCulture) ?? "name:" + Chat.Name;

    /* Строка, к которой нужно прокрутить ленту (представление следит за ней); -1 — не трогать */
    [ObservableProperty] public partial int ScrollTarget { get; set; } = -1;

    /* Сообщение в середине экрана — для шкалы и сессии; ставит представление при прокрутке */
    [ObservableProperty] public partial int VisibleMessageIndex { get; set; }

    public string VisibleMonth => Chat.Messages.Count == 0 ? "" :
        Ru.TextInfo.ToTitleCase(Chat.Messages[Math.Clamp(VisibleMessageIndex, 0, Chat.Messages.Count - 1)].Date.ToString("MMMM yyyy", Ru));

    partial void OnVisibleMessageIndexChanged(int value)
    {
        OnPropertyChanged(nameof(VisibleMonth));
        OnPropertyChanged(nameof(CurrentWeek));
    }

    // ---- шкала по неделям ----

    public sealed record Week(DateOnly Start, int Count, int FirstMessage);

    public IReadOnlyList<Week> Weeks { get; }

    public int CurrentWeek
    {
        get
        {
            if (Chat.Messages.Count == 0 || Weeks.Count == 0) return -1;
            var d = Chat.Messages[Math.Clamp(VisibleMessageIndex, 0, Chat.Messages.Count - 1)].Day;
            var w = Weeks.Count - 1;
            while (w > 0 && Weeks[w].Start > d) w--;
            return w;
        }
    }

    List<Week> BuildWeeks()
    {
        var list = new List<Week>();
        if (Chat.Messages.Count == 0) return list;
        static DateOnly Monday(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
        var start = Monday(Chat.Messages[0].Day);
        var end = Monday(Chat.Messages[^1].Day);
        var counts = new Dictionary<DateOnly, (int Count, int First)>();
        foreach (var m in Chat.Messages)
        {
            var w = Monday(m.Day);
            counts[w] = counts.TryGetValue(w, out var c) ? (c.Count + 1, c.First) : (1, m.Index);
        }
        // Больше 160 недель (три года) — столбики сливаются: шкала идёт по месяцам
        var byMonth = (end.DayNumber - start.DayNumber) / 7 > 160;
        if (byMonth)
        {
            foreach (var g in Chat.Messages.GroupBy(m => new DateOnly(m.Date.Year, m.Date.Month, 1)))
                list.Add(new Week(g.Key, g.Count(), g.First().Index));
            return list;
        }
        for (var w = start; w <= end; w = w.AddDays(7))
            list.Add(counts.TryGetValue(w, out var c) ? new Week(w, c.Count, c.First) : new Week(w, 0, -1));
        return list;
    }

    [RelayCommand]
    void GoToWeek(int week)
    {
        if (week < 0 || week >= Weeks.Count) return;
        var target = Weeks[week].FirstMessage;
        if (target < 0) target = Weeks.Skip(week).FirstOrDefault(w => w.FirstMessage >= 0)?.FirstMessage ?? Chat.Messages.Count - 1;
        GoToMessage(target);
    }

    // ---- переходы ----

    public void GoToMessage(int messageIndex, bool remember = true)
    {
        if (Chat.Messages.Count == 0) return;
        messageIndex = Math.Clamp(messageIndex, 0, Chat.Messages.Count - 1);
        if (remember) { history.Add(VisibleMessageIndex); OnPropertyChanged(nameof(CanGoBack)); }
        if (!rowOfMessage.TryGetValue(messageIndex, out var row)) return;
        foreach (var item in Feed)
            switch (item)
            {
                case MessageItem mi when mi.IsTarget: mi.IsTarget = false; break;
                case ServiceItem si when si.IsTarget: si.IsTarget = false; break;
            }
        switch (Feed[row])
        {
            case MessageItem mi: mi.IsTarget = true; break;
            case ServiceItem si: si.IsTarget = true; break;
        }
        ScrollTarget = -1;
        ScrollTarget = row;
        VisibleMessageIndex = messageIndex;
    }

    public bool CanGoBack => history.Count > 0;

    [RelayCommand]
    void GoBack()
    {
        if (history.Count == 0) return;
        var last = history[^1];
        history.RemoveAt(history.Count - 1);
        OnPropertyChanged(nameof(CanGoBack));
        GoToMessage(last, remember: false);
    }

    [RelayCommand] void GoToStart() => GoToMessage(0);
    [RelayCommand] void GoToEnd() => GoToMessage(Chat.Messages.Count - 1);

    [RelayCommand]
    void OpenReply(ReplyPreview? reply)
    {
        if (reply is not null && reply.MessageIndex >= 0) GoToMessage(reply.MessageIndex);
    }

    [RelayCommand]
    async Task OpenLink(string? url)
    {
        if (!string.IsNullOrEmpty(url)) await Platform.OpenUrlAsync(url);
    }

    [RelayCommand]
    async Task OpenMedia(MessageItem? item)
    {
        if (item?.Media is not { Source: { } m }) return;
        if (item.Media is PictureVm { Spoiler: true, Revealed: false } p) { p.Revealed = true; return; }
        if (m.Kind == MessageKind.Photo) { Viewer = new MediaViewerViewModel(this, m); return; }
        if (m.File.IsMissing) return;
        // Видео, кружок, GIF — во встроенном плеере поверх ленты; голосовое и аудио — прямо в пузыре
        if (Player.Available && m.Kind is MessageKind.Video or MessageKind.VideoNote or MessageKind.Animation)
        {
            Video = new VideoViewerViewModel(this, m);
            return;
        }
        if (Player.Available && item.Media is AudioVm a) { PlayAudio(a); return; }
        if (!Player.Available && Player.Problem is { } why) PlayerProblem = why;
        await OpenExternalAsync(m.File);
    }

    /* Вопрос перед открытием файла в другой программе (настройка «Спрашивать…»); задаёт оболочка, без неё — не спрашиваем */
    public Func<string, Task<bool>>? Confirm { get; set; }

    /* Открыть файл системой: программы и скрипты не открываются никогда (UnsafeFile), остальное — после вопроса, если он включён */
    public async Task OpenExternalAsync(MediaFile file)
    {
        try
        {
            if (file.Path is { } path) UnsafeFile.Check(path);
            if (Settings.ConfirmOpen && Confirm is not null && !await Confirm(Path.GetFileName(file.Path ?? "файл"))) return;
            await Platform.OpenFileAsync(Chat, file);
        }
        catch (UnsafeFile e) { PlayerProblem = e.Message; }
    }

    /* Видео во встроенном плеере (null — закрыт) */
    [ObservableProperty] public partial VideoViewerViewModel? Video { get; set; }

    partial void OnVideoChanged(VideoViewerViewModel? oldValue, VideoViewerViewModel? newValue)
    {
        if (newValue is not null) AutoPlay(null);   // открыли видео поверх ленты — сам по себе кружок не играет
        if (newValue is null) Player.Stop();
    }

    /* Почему открылось системным плеером — один раз за чат подсказка внизу */
    [ObservableProperty] public partial string? PlayerProblem { get; set; }

    AudioVm? playing;

    void PlayAudio(AudioVm a)
    {
        if (Player.Current == a.Source && a.Source is not null) { Player.Toggle(); return; }
        if (playing is not null) { playing.IsPlaying = false; playing.Progress = 0; playing.Elapsed = null; }
        // Новый «играющий» назначается после запуска: Play сначала останавливает прежнее воспроизведение, и это уведомление
        // не должно сбросить уже новое голосовое
        playing = null;
        if (!Player.Play(Chat, a.Source!, video: false)) { PlayerProblem = Player.Error; return; }
        playing = a;
        SyncAudio(null);
    }

    void SyncAudio(string? property)
    {
        if (playing is null) return;
        // Ошибка, пришедшая уже после запуска (повреждённый файл, неизвестный кодек), — тоже на экран
        if (property == nameof(Player.Error) && Player.Error is { } err) PlayerProblem = err;
        if (Player.Current != playing.Source) { playing.IsPlaying = false; playing.Progress = 0; playing.Elapsed = null; playing = null; return; }
        playing.IsPlaying = Player.IsPlaying;
        playing.Progress = Player.Position;
        playing.Elapsed = Duration.Format((int)(Player.TimeMs / 1000));
    }

    [RelayCommand]
    async Task OpenLocation(MessageItem? item)
    {
        if (item?.Media is LocationVm l) await Platform.OpenUrlAsync(l.Url);
    }

    // ---- избранное ----

    /* Ключ чата в списке чатов и избранном */
    public string LibraryKey => libraryKey ??= Library.KeyOf(Chat);
    string? libraryKey;

    /* Пути, которыми открыт именно этот чат. У другой открытой выгрузки того же чата они свои, а ключ общий */
    internal IReadOnlyList<string> ListedPaths { get; set; } = [];

    /* Кружок чата в шапке и «Информации»: свой вид или буквы */
    [ObservableProperty] public partial Face? Face { get; set; }

    /* Чат уже хранится в папке программы - предлагать копию незачем */
    [ObservableProperty] public partial bool IsSaved { get; set; }

    /* Добавить или убрать сообщение; делает оболочка - избранное общее для всех чатов */
    public Func<Message, Task>? ToggleFavorite { get; set; }
    public Func<IReadOnlyList<Message>, Task>? AddFavorites { get; set; }

    public IReadOnlySet<int> Favorites { get; private set; } = new HashSet<int>();

    internal void ShowFavorites(IReadOnlySet<int> ids)
    {
        if (Favorites.SetEquals(ids)) return;
        var changed = Favorites.Union(ids).Except(Favorites.Intersect(ids)).ToHashSet();
        Favorites = ids;
        foreach (var id in changed)
            if (Chat.FindById(id) is { } m && rowOfMessage.TryGetValue(m.Index, out var row) && row < Feed.Count && Feed[row] is MessageItem item) item.IsFavorite = ids.Contains(id);
        Info.FavoritesChanged();
    }

    /* item null - сообщение в середине экрана (Ctrl+D) */
    [RelayCommand]
    async Task Favorite(MessageItem? item)
    {
        var m = item?.Message ?? (Chat.Messages.Count > 0 ? Chat.Messages[Math.Clamp(VisibleMessageIndex, 0, Chat.Messages.Count - 1)] : null);
        if (m is null or ServiceMessage || ToggleFavorite is null) return;
        await ToggleFavorite(m);
    }

    /* Состояние для файла сессии */
    public Session ToSession(IReadOnlyList<string> paths) => new()
    {
        Paths = paths, ChatId = Chat.Id, ChatName = Chat.Name,
        AnchorMessageId = Chat.Messages.Count > 0 ? Chat.Messages[Math.Clamp(VisibleMessageIndex, 0, Chat.Messages.Count - 1)].Id : null,
        // карточка участника не сохраняется: в сессии нет участника, а пустой раздел после загрузки бесполезен
        MeId = Me?.Id, InfoTab = Info.Tab == InfoViewModel.ProfileTab ? 0 : Info.Tab, StatsOpen = IsStatsOpen,
        Search = Search.IsOpen ? new SessionSearch(Search.Text, Search.Regex, Search.Author?.Id,
            Search.Since is { } a ? DateOnly.FromDateTime(a.Date) : null, Search.Until is { } b ? DateOnly.FromDateTime(b.Date) : null, Search.KindFilter) : null,
    };

    /* Вернуть состояние из файла сессии; закладки старых сессий становятся избранным */
    public void Apply(Session s)
    {
        // Всё, чего нет в сессии, сбрасывается: сессия без «я» и без поиска — это тоже состояние
        var who = s.MeId is { } me ? Chat.Participants.FirstOrDefault(p => p.Id == me) : null;
        if (who != Me) SetMe(who);
        // Закладки из сессий до версии 1.1 переходят в общее избранное
        var marked = s.Bookmarks.Select(b => Chat.FindById(b.MessageId)).OfType<Message>().Where(m => !Favorites.Contains(m.Id)).ToList();
        if (marked.Count > 0 && AddFavorites is not null) _ = AddFavorites(marked);
        Info.Tab = s.InfoTab == InfoViewModel.ProfileTab ? 0 : s.InfoTab;
        if (s.Search is { } q) Search.Restore(q, Chat.Participants.FirstOrDefault(p => p.Id == q.AuthorId));
        else if (Search.IsOpen) Search.CloseCommand.Execute(null);
        // Место в ленте — после поиска: восстановленный поиск подсвечивает совпадения, но к последнему не перескакивает
        if (s.AnchorMessageId is { } id && Chat.FindById(id) is { } m) GoToMessage(m.Index, remember: false);
        IsStatsOpen = s.StatsOpen;
    }

    /* Статистика вместо ленты; считается при первом открытии */
    [ObservableProperty] public partial bool IsStatsOpen { get; set; }
    StatsViewModel? stats;
    public StatsViewModel? Stats => IsStatsOpen ? stats ??= new StatsViewModel(this) : stats;

    partial void OnIsStatsOpenChanged(bool value) { OnPropertyChanged(nameof(Stats)); if (value) AutoPlay(null); }   // лента скрыта — кружок не играет

    [RelayCommand] void ToggleStats() => IsStatsOpen = !IsStatsOpen;

    /* Просмотр фото поверх ленты (null — закрыт) */
    [ObservableProperty] public partial MediaViewerViewModel? Viewer { get; set; }

    // ---- «кто я» ----

    /* Плашка над лентой «Вы — имя: ваши сообщения справа» */
    public string? MeText => Me is null ? null : $"Вы — {Me.Name}: ваши сообщения справа";

    [RelayCommand] void ClearMe() => SetMe(null);

    /* Кнопка скорости у голосового: 1 → 1,5 → 2 → 1; меняется и у играющего (настройка задаёт, с какой начинать) */
    [RelayCommand] void CycleSpeed() => Player.Rate = Player.Rate >= 1.9f ? 1f : Player.Rate >= 1.4f ? 2f : 1.5f;

    /* Закреплённое сообщение — последнее закреплённое по служебным «закрепляет сообщение»; щелчок ведёт к нему */
    public Message? Pinned => pinned ??= Chat.Messages.OfType<ServiceMessage>().Where(x => x.PinnedMessageId is not null)
        .Select(x => Chat.FindById(x.PinnedMessageId!.Value)).LastOrDefault(x => x is not null);
    Message? pinned;
    public string? PinnedText => Pinned is { } p ? System.Text.RegularExpressions.Regex.Replace(p.SafePreview.Trim(), @"\s+", " ") : null;

    /* Закреплённое видно, пока не открыт поиск: строка поиска со своими кнопками занимает его место */
    public bool ShowPinned => PinnedText is not null && !Search.IsOpen;

    [RelayCommand] void GoToPinned() { if (Pinned is { } p) GoToMessage(p.Index); }

    public void SetMe(Participant? me)
    {
        Me = me;
        OnPropertyChanged(nameof(MeText));
        if (me is null) Settings.Me.Remove(Key); else Settings.Me[Key] = me.Id;
        var anchor = VisibleMessageIndex;
        Feed.Clear();
        rowOfMessage.Clear();
        foreach (var f in BuildFeed()) Feed.Add(f);
        Info.MeChanged();
        GoToMessage(anchor, remember: false);
    }

    // ---- лента ----

    IEnumerable<FeedItem> BuildFeed()
    {
        var showAuthors = !Chat.IsChannel && Chat.Kind is not (ChatKind.Personal or ChatKind.Bot or ChatKind.Saved);
        var time = Settings.Time24 ? "HH:mm" : "h:mm tt";
        var messages = Chat.Messages;
        var year = DateTime.Now.Year;
        DateOnly? day = null;
        var row = 0;
        for (var i = 0; i < messages.Count; i++)
        {
            var m = messages[i];
            if (Chat.IsMerged && i > 0 && Chat.Index.GapAfter(i - 1) is { } gap)
            {
                row++;
                yield return new NoteItem { MessageIndex = i, IsHole = true, Text = $"Пропуск {gap.From:d MMMM} — {gap.To:d MMMM}: этих дней нет ни в одном из экспортов" };
            }
            // Склейка: стык (вне перекрытий — там версии чередуются) и пропуск между экспортами
            if (Chat.IsMerged && Chat.Index.SeamAt(i) is { } seam && !Chat.Merge.Overlaps.Any(o => m.Date >= o.From && m.Date <= o.To))
            {
                var src = Chat.Sources[seam.ToSource];
                row++;
                yield return new NoteItem { MessageIndex = i, Text = $"Дальше — экспорт «{src.DisplayName}» ({src.First:d MMMM} — {src.Last:d MMMM})" };
            }
            if (m.Day != day)
            {
                day = m.Day;
                var title = m.Date.Year == year ? m.Date.ToString("d MMMM", Ru) : m.Date.ToString("d MMMM yyyy", Ru);
                row++;
                yield return new DayItem { MessageIndex = i, Title = title };
            }
            if (m is ServiceMessage s)
            {
                rowOfMessage[i] = row++;
                yield return new ServiceItem { MessageIndex = i, Text = s.Description };
                continue;
            }
            var prev = i > 0 ? messages[i - 1] : null;
            var next = i + 1 < messages.Count ? messages[i + 1] : null;
            bool Same(Message? o) => o is not null && !o.IsService && o.Author == m.Author && o.Day == m.Day && Math.Abs((o.Date - m.Date).TotalMinutes) < 10;
            var first = !Same(prev);
            var last = !Same(next);
            var isOut = Me is not null && m.Author == Me;
            rowOfMessage[i] = row++;
            var media = MediaFor(m);
            yield return new MessageItem
            {
                MessageIndex = i, Message = m, Owner = this, IsOut = isOut,
                ShowName = showAuthors && !isOut && first, GroupStart = first || Chat.IsChannel, ShowAvatar = showAuthors && !isOut && last, AvatarSpace = showAuthors && !isOut,
                Tail = last, Time = m.Date.ToString(time, Ru),
                Reply = m.ReplyTo is { } r ? new ReplyPreview(r.Author?.Name ?? Chat.Name, Short(r.SafePreview), r.Author?.ColorIndex ?? 5, r.Index)
                    : m.ReplyToId is { } rid ? new ReplyPreview("Сообщение", $"№{rid} нет в экспорте", 5, -1) : null,
                Reactions = m.Reactions.Select(x => new ReactionChip
                {
                    Emoji = x.IsCustom ? "✦" : x.Emoji, Count = x.Count, Owner = this,
                    File = x.DocumentId is { } doc ? MediaFile.From(doc, null) is { } f ? f with { Source = m.SourceIndex } : null : null,
                }).ToList(),
                Media = media,
                BubbleMaxWidth = media is PictureVm { IsSticker: false, IsRound: false } pic ? pic.DisplayWidth : Chat.IsChannel ? ChannelWidth : 480,
                FillWidth = Chat.IsChannel && media is not PictureVm { IsSticker: true } and not PictureVm { IsRound: true },
            };
        }
    }

    static string Short(string s)
    {
        // Одна строка без пустых краёв: цитата, начатая с переноса строки, иначе съезжает вправо
        s = System.Text.RegularExpressions.Regex.Replace(s.Trim(), @"\s+", " ");
        return s.Length > 120 ? s[..119] + "…" : s;
    }

    /* Посты канала — ровной колонкой одной ширины (решение владельца 03.12), как у каналов в Telegram. Это наибольшая ширина:
       на телефоне колонка уже, по экрану */
    const double ChannelWidth = 500;

    MediaVm? MediaFor(Message m)
    {
        switch (m)
        {
            case MediaMessage x when x.Kind is MessageKind.Photo or MessageKind.Video or MessageKind.Animation or MessageKind.VideoNote or MessageKind.Sticker:
            {
                var isSticker = x.Kind == MessageKind.Sticker;
                var round = x.Kind == MessageKind.VideoNote;
                var maxW = isSticker ? 160.0 : round ? 200 : Chat.IsChannel ? ChannelWidth : 330;
                double w = x.Width ?? 800, h = x.Height ?? 600;
                var k = Math.Min(maxW / w, (isSticker ? 160 : 420) / h);
                var dw = round ? 200 : Chat.IsChannel && !isSticker ? ChannelWidth : Math.Max(isSticker ? 80 : 160, w * k);
                if (Chat.IsChannel && !isSticker && !round) k = ChannelWidth / w;
                var dh = round ? 200 : Math.Min(Chat.IsChannel ? 560 : 420, Math.Max(isSticker ? 80 : 90, h * k));
                var thumbFile = x.Kind == MessageKind.Photo || isSticker ? x.File : x.Thumbnail;
                if (isSticker && x.File.Path?.EndsWith(".tgs", StringComparison.OrdinalIgnoreCase) == true) thumbFile = x.Thumbnail;
                return new PictureVm
                {
                    Source = x, Owner = this, File = thumbFile, DisplayWidth = dw, DisplayHeight = dh,
                    IsVideo = x.Kind is MessageKind.Video or MessageKind.Animation or MessageKind.VideoNote, IsRound = round, IsSticker = isSticker,
                    Spoiler = x.Spoiler,
                    Badge = x.Kind == MessageKind.Animation ? "GIF" : x.DurationSeconds is { } d && x.Kind != MessageKind.Photo ? Duration.Format(d) : null,
                };
            }
            case MediaMessage x when x.Kind is MessageKind.Voice or MessageKind.Audio:
            {
                var voice = x.Kind == MessageKind.Voice;
                var dur = x.DurationSeconds is { } secs ? Duration.Format(secs) : "";
                var sizeText = x.File.Size is { } bytes ? Plural.Size(bytes) : "";
                return new AudioVm
                {
                    Source = x, IsVoice = voice,
                    Title = voice ? dur : x.Title ?? x.FileName ?? "Аудио",
                    Subtitle = x.File.IsMissing ? "не выгружен: " + x.File.MissingReason
                        : voice ? sizeText : string.Join(" · ", new[] { x.Performer, dur }.Where(t => !string.IsNullOrEmpty(t))),
                    Wave = voice ? Wave(x.Id, 34) : [],
                };
            }
            case MediaMessage x:
                // Подпись (file_name) может не совпадать с настоящим файлом: показываем настоящее расширение, если оно другое
                var real = x.File.Path is { } fp ? Path.GetFileName(fp) : null;
                var shown = x.FileName ?? real ?? "файл";
                if (real is not null && !string.Equals(Path.GetExtension(real), Path.GetExtension(shown), StringComparison.OrdinalIgnoreCase))
                    shown += $" (файл {real})";
                return new FileVm
                {
                    Source = x, Name = shown, IsMissing = x.File.IsMissing,
                    Info = x.File.IsMissing ? $"{(x.File.Size is { } s ? Plural.Size(s) + " · " : "")}не выгружен: {x.File.MissingReason}"
                        : x.File.Size is { } size ? Plural.Size(size) : "",
                };
            case PollMessage p: return new PollVm { Source = null, Poll = p.Poll };
            case LocationMessage l: return new LocationVm { Source = null, Title = l.Preview, Address = l.Address, Url = l.MapUrl };
            case ContactMessage c: return new ContactVm { Source = null, Name = c.FullName, Phone = c.Phone, Avatar = new Avatar(new Participant("c" + c.Phone, c.FullName).Initials, (c.Phone?.Length ?? 0) % 7) };
            default: return null;
        }
    }

    /* Волна голосового: в экспорте её нет — рисуем постоянную по номеру сообщения, чтобы у разных голосовых она отличалась */
    static IReadOnlyList<double> Wave(int seed, int n)
    {
        var r = new Random(seed);
        return Enumerable.Range(0, n).Select(i => 0.2 + 0.8 * Math.Abs(Math.Sin(i * 0.7 + r.NextDouble() * 2) * (0.5 + r.NextDouble() / 2))).ToList();
    }

    // ---- поиск: подсветка в ленте ----

    internal void ApplyHits(IReadOnlyList<SearchHit> hits, int current)
    {
        foreach (var item in Feed.OfType<MessageItem>())
        {
            if (item.Highlights.Count > 0) item.Highlights = [];
            item.IsCurrentHit = false;
        }
        for (var i = 0; i < hits.Count; i++)
        {
            var h = hits[i];
            if (!rowOfMessage.TryGetValue(h.Message.Index, out var row) || Feed[row] is not MessageItem mi) continue;
            mi.Highlights = h.Ranges.Where(r => r.Start + r.Length <= mi.Message.Text.Plain.Length).ToList();
            mi.IsCurrentHit = i == current;
        }
    }

    internal CancellationToken NewSearch()
    {
        searchCts?.Cancel();
        searchCts = new CancellationTokenSource();
        return searchCts.Token;
    }

    void OnPlayer(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => SyncAudio(e.PropertyName);

    /* Играет ли сейчас что-то из этого чата (общий плеер — один на приложение) */
    public bool OwnsPlayback => Player.Current is { } m && Chat.FindById(m.Id) == m;

    // ---- кружки и GIF сами, без звука, пока на экране (настройка «Воспроизводить кружки и GIF сами») ----

    Player? auto;
    PictureVm? autoTarget;
    readonly HashSet<int> autoFailed = [];   // не обычный контейнер (MediaFormat) — больше не пробуем

    /* Играть этот кружок или GIF (null — остановить). Свой плеер, без звука и по кругу: общий занят голосовыми и просмотром */
    public void AutoPlay(PictureVm? target)
    {
        if (target is not null && (!Settings.Autoplay || !Player.Available || Video is not null || !target.CanAutoplay || autoFailed.Contains(target.Source?.Id ?? 0))) target = null;
        if (ReferenceEquals(target, autoTarget)) return;
        if (autoTarget is not null) autoTarget.Live = null;
        autoTarget = target;
        if (target?.Source is not { } m) { auto?.Stop(); return; }
        if (auto is null)
        {
            auto = new Player();
            auto.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(Services.Player.Frame) || autoTarget is not { } t) return;
                t.Live = null;   // тот же кадр заново: Image перерисовывается по смене свойства
                t.Live = auto.Frame;
            };
        }
        if (!auto.Play(Chat, m, video: true, loop: true)) { autoTarget = null; autoFailed.Add(m.Id); }
    }

    public void Dispose()
    {
        searchCts?.Cancel();
        AutoPlay(null);
        auto?.Dispose();
        Player.PropertyChanged -= OnPlayer;
        if (OwnsPlayback) Player.Stop();   // закрытие соседнего чата не прерывает то, что играет в текущем
        Chat.Dispose();
    }
}
