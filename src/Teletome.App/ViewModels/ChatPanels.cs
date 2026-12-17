using Avalonia.Media;
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Teletome.App.Services;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.ViewModels;

/* Поиск по чату (Ctrl+F): строка поверх шапки, фильтры «фишками», список совпадений, следующее/предыдущее */
public sealed partial class SearchViewModel(ChatViewModel chat) : ViewModelBase
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    IReadOnlyList<SearchHit> hits = [];

    [ObservableProperty] public partial bool IsOpen { get; set; }
    [ObservableProperty] public partial string Text { get; set; } = "";
    [ObservableProperty] public partial Participant? Author { get; set; }
    [ObservableProperty] public partial DateTimeOffset? Since { get; set; }
    [ObservableProperty] public partial DateTimeOffset? Until { get; set; }
    [ObservableProperty] public partial bool Regex { get; set; }
    [ObservableProperty] public partial int Current { get; set; } = -1;
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial bool ShowResults { get; set; }

    /* Вид сообщений кнопками под строкой поиска (макет): photo, video, file, voice, link, poll; null — любые */
    [ObservableProperty] public partial string? KindFilter { get; set; }
    partial void OnKindFilterChanged(string? value) { OnPropertyChanged(string.Empty); Rerun(); }
    public bool IsPhoto => KindFilter == "photo";
    public bool IsVideo => KindFilter == "video";
    public bool IsFile => KindFilter == "file";
    public bool IsVoice => KindFilter == "voice";
    public bool IsLink => KindFilter == "link";
    public bool IsPoll => KindFilter == "poll";
    public string AuthorText => Author is null ? "Автор" : Author.Name.Split(' ')[0];
    public string PeriodText => HasPeriod ? $"{(Since is { } a ? Dates.Day(a.Date, shortMonth: true, year: false) : "…")} — {(Until is { } b ? Dates.Day(b.Date, shortMonth: true, year: false) : "…")}" : "Период";

    [RelayCommand] void SetKind(string? k) => KindFilter = KindFilter == k ? null : k;
    [RelayCommand] void PickAuthor(Participant? p) => Author = Author == p ? null : p;
    [RelayCommand] void ToggleResults() => ShowResults = !ShowResults && Results.Count > 0;

    /* Сменились параметры поиска или формат даты в настройках — открытый поиск пересчитывается */
    internal void Refresh() { if (IsOpen) Rerun(); }

    static IReadOnlySet<MessageKind> KindsOf(string? k) => k switch
    {
        "photo" => new HashSet<MessageKind> { MessageKind.Photo },
        "video" => new HashSet<MessageKind> { MessageKind.Video, MessageKind.Animation, MessageKind.VideoNote },
        "file" => new HashSet<MessageKind> { MessageKind.File },
        "voice" => new HashSet<MessageKind> { MessageKind.Voice },   // аудиофайлы — отдельный раздел, как в «Информации»
        "poll" => new HashSet<MessageKind> { MessageKind.Poll },
        _ => new HashSet<MessageKind>(),
    };

    public ObservableCollection<SearchRow> Results { get; } = [];
    public IReadOnlyList<Participant> Participants => chat.Chat.Participants;
    public bool HasAuthor => Author is not null;
    public bool HasPeriod => Since is not null || Until is not null;
    public bool HasFilters => HasAuthor || HasPeriod;
    public string AuthorChip => Author is null ? "" : "Автор: " + Author.Name + "  ✕";
    public string PeriodChip => HasPeriod ? $"Период: {Since?.ToString("d MMM", Ru) ?? "…"} — {Until?.ToString("d MMM", Ru) ?? "…"}  ✕" : "";
    /* Счёт от свежего, как в Telegram: «1 из 94» — самое новое совпадение, стрелка вверх — к более старым */
    public string CountText => hits.Count == 0 ? Status : $"{hits.Count - Current} из {hits.Count}";
    public string FoundText => hits.Count > Results.Count ? $"Найдено {hits.Count:N0} · показаны {Results.Count} свежих" : $"Найдено {hits.Count:N0} · свежие сверху";

    /* Пока поля восстанавливаются из сессии, каждое изменение поиск не запускает — запускается один, в конце */
    bool suppress;

    void Rerun() { if (!suppress) _ = RunAsync(); }

    partial void OnTextChanged(string value) => Rerun();
    partial void OnAuthorChanged(Participant? value) { OnPropertyChanged(nameof(HasAuthor)); OnPropertyChanged(nameof(AuthorChip)); OnPropertyChanged(nameof(AuthorText)); OnPropertyChanged(nameof(HasFilters)); Rerun(); }
    partial void OnSinceChanged(DateTimeOffset? value) { OnPropertyChanged(nameof(HasPeriod)); OnPropertyChanged(nameof(PeriodChip)); OnPropertyChanged(nameof(PeriodText)); OnPropertyChanged(nameof(HasFilters)); Rerun(); }
    partial void OnUntilChanged(DateTimeOffset? value) { OnPropertyChanged(nameof(HasPeriod)); OnPropertyChanged(nameof(PeriodChip)); OnPropertyChanged(nameof(PeriodText)); OnPropertyChanged(nameof(HasFilters)); Rerun(); }
    partial void OnRegexChanged(bool value) => Rerun();

    [RelayCommand]
    void Open()
    {
        IsOpen = true;
        ShowResults = Results.Count > 0;
    }

    [RelayCommand]
    void Close()
    {
        IsOpen = false;
        ShowResults = false;
        Text = "";
        Author = null;
        Since = Until = null;
        KindFilter = null;
        chat.ApplyHits([], -1);
    }

    [RelayCommand] void ClearAuthor() => Author = null;
    [RelayCommand] void ClearPeriod() { Since = null; Until = null; }

    /* Фильтр «только этот участник» из карточки участника */
    public void FilterBy(Participant p)
    {
        IsOpen = true;
        Author = p;
    }

    async Task RunAsync()
    {
        var ct = chat.NewSearch();
        var q = new SearchQuery
        {
            Text = Text.Trim(), Regex = Regex, AuthorId = Author?.Id,
            MatchCase = chat.Settings.SearchMatchCase, FoldYo = chat.Settings.SearchFoldYo, WordForms = chat.Settings.SearchWordForms,
            Since = Since is { } s ? DateOnly.FromDateTime(s.Date) : null, Until = Until is { } u ? DateOnly.FromDateTime(u.Date) : null,
            Kinds = KindsOf(KindFilter), WithLinks = KindFilter == "link",
        };
        Error = null;
        if (q.IsEmpty)
        {
            restoring = false;
            hits = [];
            Results.Clear();
            Current = -1;
            Status = "";
            ShowResults = false;
            chat.ApplyHits([], -1);
            OnPropertyChanged(nameof(CountText));
            return;
        }
        try
        {
            await Task.Delay(150, ct);   // не искать на каждую букву, пока печатают
            var found = await new ChatSearch().FindAsync(chat.Chat, q, ct);
            if (ct.IsCancellationRequested) return;
            hits = found;
            Results.Clear();
            for (var i = found.Count - 1; i >= 0 && Results.Count < 300; i--) Results.Add(new SearchRow(found[i], i));   // свежие — сверху, как в Telegram
            Status = found.Count == 0 ? "ничего" : "";
            ShowResults = found.Count > 0;
            OnPropertyChanged(nameof(FoundText));
            Current = found.Count - 1;
            Show();
        }
        catch (OperationCanceledException) { }
        catch (SearchException e) { restoring = false; Error = e.Message; Status = "ошибка"; OnPropertyChanged(nameof(CountText)); }
    }

    bool restoring;

    /* Поиск из сессии: поля и фильтры как были, совпадения подсвечены, но лента остаётся на сохранённом месте */
    public void Restore(Teletome.Core.SessionSearch q, Participant? author)
    {
        suppress = true;
        try
        {
            IsOpen = true;
            Author = author;
            Since = q.Since is { } a ? new DateTimeOffset(a.ToDateTime(TimeOnly.MinValue)) : null;
            Until = q.Until is { } b ? new DateTimeOffset(b.ToDateTime(TimeOnly.MinValue)) : null;
            Regex = q.Regex;
            KindFilter = q.Kind is "photo" or "video" or "file" or "voice" or "link" or "poll" ? q.Kind : null;
            Text = q.Text;
        }
        finally { suppress = false; }
        restoring = true;
        _ = RunAsync();
    }

    void Show()
    {
        chat.ApplyHits(hits, Current);
        OnPropertyChanged(nameof(CountText));
        foreach (var r in Results) r.IsCurrent = r.HitIndex == Current;
        if (restoring) { restoring = false; ShowResults = false; return; }
        if (Current >= 0 && Current < hits.Count) chat.GoToMessage(hits[Current].Message.Index, remember: false);
    }

    /* «Вверх» — к более раннему совпадению (Shift+Enter), «вниз» — к более позднему (Enter) */
    [RelayCommand] void Previous() { if (hits.Count == 0) return; Current = (Current - 1 + hits.Count) % hits.Count; Show(); }
    [RelayCommand] void Next() { if (hits.Count == 0) return; Current = (Current + 1) % hits.Count; Show(); }

    [RelayCommand]
    void Pick(SearchRow? row)
    {
        if (row is null) return;
        Current = row.HitIndex;
        ShowResults = false;
        Show();
    }
}

public sealed partial class SearchRow(SearchHit hit, int index) : ObservableObject
{
    public SearchHit Hit { get; } = hit;
    public int HitIndex { get; } = index;
    public string Author => Hit.Message.Author?.Name ?? "—";
    public Avatar? Avatar => Hit.Message.Author is { } a ? new Avatar(a.Initials, a.ColorIndex) : null;
    public string Date => Dates.Day(Hit.Message.Date, shortMonth: true, year: Hit.Message.Date.Year != DateTime.Now.Year);

    /* Кусок текста вокруг совпадения: до, совпадение, после */
    public (string Before, string Match, string After) Snippet
    {
        get
        {
            var text = ChatSearch.Searchable(Hit.Message).Replace('\n', ' ');
            if (Hit.Ranges.Count == 0) return (Hit.Message.Preview.Replace('\n', ' '), "", "");
            var (s, l) = Hit.Ranges[0];
            // Немного слов до совпадения, с границы слова: при 30 знаках на телефоне само совпадение уходило за многоточие
            var from = Math.Max(0, s - 20);
            if (from > 0 && text.IndexOf(' ', from, s - from) is var space and >= 0) from = space + 1;
            return ((from > 0 ? "…" : "") + text[from..s], text.Substring(s, l), text[(s + l)..Math.Min(text.Length, s + l + 120)]);
        }
    }

    public string Before => Snippet.Before;
    public string Match => Snippet.Match;
    public string After => Snippet.After;
    [ObservableProperty] public partial bool IsCurrent { get; set; }
}

/* «Перейти к дате» (Ctrl+G): месяц сеткой, дни с сообщениями отмечены точкой */
public sealed partial class CalendarViewModel : ViewModelBase
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly ChatViewModel chat;
    readonly HashSet<DateOnly> days;

    public CalendarViewModel(ChatViewModel chat)
    {
        this.chat = chat;
        days = chat.Chat.Index.Days.ToHashSet();
        Month = chat.Chat.Last is { } l ? new DateOnly(l.Year, l.Month, 1) : new DateOnly(DateTime.Now.Year, DateTime.Now.Month, 1);
    }

    [ObservableProperty] public partial bool IsOpen { get; set; }
    [ObservableProperty] public partial DateOnly Month { get; set; }
    [ObservableProperty] public partial DateOnly? Selected { get; set; }

    public string MonthTitle => Ru.TextInfo.ToTitleCase(Month.ToString("MMMM yyyy", Ru));
    public IReadOnlyList<CalendarDay> Cells
    {
        get
        {
            var first = Month.AddDays(-(((int)Month.DayOfWeek + 6) % 7));
            return Enumerable.Range(0, 42).Select(i => first.AddDays(i))
                .Select(d => new CalendarDay(d, d.Month == Month.Month, days.Contains(d), d == Selected)).ToList();
        }
    }

    partial void OnMonthChanged(DateOnly value) { OnPropertyChanged(nameof(MonthTitle)); OnPropertyChanged(nameof(Cells)); }
    partial void OnSelectedChanged(DateOnly? value) => OnPropertyChanged(nameof(Cells));

    [RelayCommand]
    void Open()
    {
        var current = chat.Chat.Messages.Count > 0 ? chat.Chat.Messages[Math.Clamp(chat.VisibleMessageIndex, 0, chat.Chat.Messages.Count - 1)].Day : (DateOnly?)null;
        if (current is { } c) { Month = new DateOnly(c.Year, c.Month, 1); Selected = c; }
        IsOpen = true;
    }

    [RelayCommand] void Close() => IsOpen = false;
    [RelayCommand] void PreviousMonth() => Month = Month.AddMonths(-1);
    [RelayCommand] void NextMonth() => Month = Month.AddMonths(1);
    /* Щелчок по дню сразу ведёт к нему (макет): к первому сообщению этого дня или ближайшего дня после */
    [RelayCommand] void Pick(CalendarDay? d) { if (d is null || !d.InMonth) return; Selected = d.Date; Go(); }

    [RelayCommand]
    void Go()
    {
        if (Selected is { } d && chat.Chat.Index.FirstOnOrAfter(d) is { } m) chat.GoToMessage(m.Index);
        IsOpen = false;
    }

    [RelayCommand]
    void First()
    {
        chat.GoToMessage(0);
        IsOpen = false;
    }
}

public sealed record CalendarDay(DateOnly Date, bool InMonth, bool HasMessages, bool IsSelected)
{
    public string Text => InMonth ? Date.Day.ToString(CultureInfo.InvariantCulture) : "";
    public bool Dot => InMonth && HasMessages;
}

/* Панель «Информация»: о чате, участники, «Общие медиа» по вкладкам */
public sealed partial class InfoViewModel : ViewModelBase
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly ChatViewModel chat;

    public InfoViewModel(ChatViewModel chat)
    {
        this.chat = chat;
    }

    public IReadOnlyList<PersonRow> People => chat.Chat.Participants.Select(p => new PersonRow(p, p == chat.Me)).ToList();

    internal void MeChanged() { OnPropertyChanged(nameof(People)); OnPropertyChanged(nameof(PeopleRanked)); OnPropertyChanged(nameof(MeName)); OnPropertyChanged(nameof(HasMe)); }
    public bool HasPeople => People.Count > 1 || !chat.Chat.IsChannel;

    public string Period => chat.Chat.First is { } f && chat.Chat.Last is { } l
        ? Dates.Range(f, l) : "сообщений нет";

    public string DaysText => Plural.Of(chat.Chat.Index.ActiveDays, "день", "дня", "дней") + " с сообщениями";
    public string Location => chat.Chat.IsMerged ? $"{chat.Chat.Sources.Count} экспорта: " + string.Join(", ", chat.Chat.Sources.Select(x => x.DisplayName)) : chat.Chat.Storage.DisplayName;

    public string MissingText
    {
        get
        {
            var n = chat.Chat.Messages.OfType<MediaMessage>().Count(m => m.File.IsMissing);
            return n == 0 ? "все файлы на месте" : Plural.Of(n, "файл", "файла", "файлов") + " " + Plural.Word(n, "не выгружен", "не выгружены", "не выгружено") + " при экспорте";
        }
    }

    // ---- склейка нескольких экспортов ----

    public bool IsMerged => chat.Chat.IsMerged;

    (DateTime From, double Days) Axis()
    {
        var from = chat.Chat.First ?? DateTime.Now;
        var to = chat.Chat.Last ?? from;
        return (from, Math.Max(1, (to - from).TotalDays));
    }

    double At(DateTime d) => Math.Clamp((d - Axis().From).TotalDays / Axis().Days, 0, 1);

    public IReadOnlyList<SourceRow> Sources => chat.Chat.Sources.Select(x => new SourceRow(x.DisplayName,
        x.First is { } f && x.Last is { } l ? Dates.Range(f, l, shortMonth: true) : "пусто", Plural.Messages(x.MessageCount),
        x.First is { } a && x.Last is { } b ? [(At(a), At(b))] : [])).ToList();

    public IReadOnlyList<(double From, double To)> Covered => chat.Chat.Sources.Where(x => x.First is not null && x.Last is not null)
        .Select(x => (At(x.First!.Value), At(x.Last!.Value))).ToList();

    public IReadOnlyList<(double From, double To)> Holes => chat.Chat.Merge.Gaps.Select(g => (At(g.From), At(g.To))).ToList();

    public IReadOnlyList<string> MergeFacts
    {
        get
        {
            var m = chat.Chat.Merge;
            var list = new List<string> { $"{Plural.Messages(chat.Chat.Messages.Count)} — {m.TotalMessages:N0} во всех файлах, повторов убрано {m.Duplicates:N0}" };
            foreach (var o in m.Overlaps) list.Add($"перекрытие {o.From:d MMM} — {o.To:d MMM}");
            if (m.EditedReplaced > 0) list.Add($"у {Plural.Of(m.EditedReplaced, "правленного сообщения", "правленных сообщений", "правленных сообщений")} взята поздняя версия");
            foreach (var g in m.Gaps) list.Add($"пропуск {g.From:d MMM} — {g.To:d MMM}: этих дней нет ни в одном экспорте");
            if (m.MediaFilled > 0) list.Add($"{Plural.Of(m.MediaFilled, "файл дополнен", "файла дополнено", "файлов дополнено")} из другого экспорта");
            return list;
        }
    }

    /* 0 — обзор (о чате, разделы медиа строками, участники), 1…8 — открытый раздел: фото, видео, файлы, голосовые, аудио,
       ссылки, опросы, избранное */
    [ObservableProperty] public partial int Tab { get; set; }

    // ---- есть ли файл ----

    /* Файла нет: его не выгрузили при экспорте или он пропал из папки выгрузки. null - файл на месте */
    internal string? WhyGone(MediaMessage m) => m.File.IsMissing
        ? m.File.MissingReason switch
        {
            "файл больше предела, заданного при экспорте" => "не выгружен: больше предела размера",
            "файлы этого типа не выбраны при экспорте" => "не выгружен: тип файлов не выбран",
            _ => "не выгружен",
        }
        : chat.Chat.Exists(m.File) ? null : "файла нет в папке выгрузки";

    /* Отбор в открытом разделе: "all", "here" - файл есть, "gone" - файла нет */
    string fileFilter = "all";
    HashSet<Message>? gone;   // раздел Tab: сообщения без файла; считается один раз при открытии раздела

    HashSet<Message> Gone => gone ??= Tab is >= 1 and <= 5
        ? chat.Chat.Index.Media(Sections[Tab - 1]).OfType<MediaMessage>().Where(m => WhyGone(m) is not null).ToHashSet<Message>() : [];
    int SectionCount => Tab is >= 1 and <= 5 ? chat.Chat.Index.Media(Sections[Tab - 1]).Count : 0;

    public bool HasFileFilter => Gone.Count > 0 && Gone.Count < SectionCount;
    public bool IsFilterAll => fileFilter == "all";
    public bool IsFilterHere => fileFilter == "here";
    public bool IsFilterGone => fileFilter == "gone";
    public string FilterAllText => $"Все {SectionCount.ToString("N0", Ru)}";
    public string FilterHereText => $"Есть {(SectionCount - Gone.Count).ToString("N0", Ru)}";
    public string FilterGoneText => $"Нет файла {Gone.Count.ToString("N0", Ru)}";

    [RelayCommand]
    void FilterFiles(string? what)
    {
        fileFilter = what ?? "all";
        FilterChanged();
        SectionChanged();
    }

    void FilterChanged()
    {
        foreach (var p in new[] { nameof(HasFileFilter), nameof(IsFilterAll), nameof(IsFilterHere), nameof(IsFilterGone), nameof(FilterAllText), nameof(FilterHereText), nameof(FilterGoneText) })
            OnPropertyChanged(p);
    }

    [RelayCommand] void ShowTile(MediaTile? t) { if (t is not null) chat.GoToMessage(t.Message.Index); }

    partial void OnTabChanged(int value)
    {
        gone = null;
        fileFilter = "all";
        FilterChanged();
        SectionChanged();
        OnPropertyChanged(nameof(IsSection));
        OnPropertyChanged(nameof(IsMediaSection));
        OnPropertyChanged(nameof(IsProfile));
        OnPropertyChanged(nameof(SectionTitle));
    }

    static readonly string[] Titles = ["Информация", "Фотографии", "Видео", "Файлы", "Голосовые сообщения", "Аудио", "Ссылки", "Опросы", "Избранное"];

    internal void FavoritesChanged() { OnPropertyChanged(nameof(SectionRows)); OnPropertyChanged(nameof(TileRows)); OnPropertyChanged(nameof(HasSections)); if (Tab == 8) SectionChanged(); }
    public bool IsSection => Tab != 0;
    public bool IsMediaSection => Tab is >= 1 and <= 8;
    public string SectionTitle => Tab == ProfileTab ? Profile?.Person.Name ?? "Участник" : Titles[Math.Clamp(Tab, 0, Titles.Length - 1)];

    // ---- карточка участника (макет): сводка и кнопки «Только его», «Это я», «Статистика» ----

    public const int ProfileTab = 10;
    [ObservableProperty] public partial PersonRow? Profile { get; set; }
    [ObservableProperty] public partial string? ProfileMessages { get; set; }
    [ObservableProperty] public partial string? ProfileLength { get; set; }
    [ObservableProperty] public partial string? ProfileDays { get; set; }
    [ObservableProperty] public partial string? ProfileHabit { get; set; }
    [ObservableProperty] public partial string? ProfileReply { get; set; }
    public bool IsProfile => Tab == ProfileTab && Profile is not null;
    public string MeButton => Profile?.IsMe == true ? "Это не я" : "Это я";

    static readonly string[] WeekdaysAcc = ["понедельник", "вторник", "среду", "четверг", "пятницу", "субботу", "воскресенье"];

    [RelayCommand]
    async Task OpenProfile(PersonRow? p)
    {
        if (p is null) return;
        Profile = p;
        Tab = ProfileTab;
        OnPropertyChanged(nameof(IsProfile));
        OnPropertyChanged(nameof(MeButton));
        ProfileMessages = Plural.Messages(p.Person.MessageCount);
        ProfileDays = null; ProfileLength = null; ProfileHabit = null; ProfileReply = null;
        var who = p.Person;
        var s = await Task.Run(() => Teletome.Core.ChatStats.Of(chat.Chat, new Teletome.Core.StatsQuery { ParticipantId = who.Id }));
        if (Profile?.Person != who) return;   // пока считали, открыли другого
        var me = s.Person;
        ProfileLength = me is { TextMessages: > 0 } ? $"в среднем {Math.Round(me.AverageLength):0} знаков в сообщении" : "текстовых сообщений нет";
        ProfileDays = $"{Plural.Of(s.ActiveDays, "день", "дня", "дней")} с сообщениями";
        var (d, h, best) = (0, 0, -1);
        for (var i = 0; i < s.Heat.Count; i++) for (var j = 0; j < s.Heat[i].Count; j++) if (s.Heat[i][j] > best) (d, h, best) = (i, j, s.Heat[i][j]);
        ProfileHabit = best > 0 ? $"Чаще всего пишет в {WeekdaysAcc[d]} в {h}:00" : null;
        ProfileReply = me?.MedianReply is { } r
            ? "отвечает в среднем за " + (r.TotalMinutes < 60 ? $"{r.TotalMinutes:0} мин" : r.TotalHours < 48 ? $"{r.TotalHours:0.#} ч".Replace('.', ',') : $"{(int)r.TotalDays} д {r.Hours} ч")
            : "на чужие сообщения почти не отвечает";
    }

    [RelayCommand] void ProfileOnly() { if (Profile is { } p) chat.Search.FilterBy(p.Person); }
    [RelayCommand]
    void ProfileMe()
    {
        if (Profile is not { } p) return;
        chat.SetMe(p.IsMe ? null : p.Person);
        Profile = new PersonRow(p.Person, chat.Me == p.Person);
        OnPropertyChanged(nameof(MeButton));
    }
    [RelayCommand]
    void ProfileStats()
    {
        if (Profile is not { } p) return;
        chat.IsStatsOpen = true;
        if (chat.Stats?.People.FirstOrDefault(x => x.Who == p.Person) is { } pick) chat.Stats.Person = pick;
    }
    public string PeopleTitle => Plural.Members(chat.Chat.Participants.Count);
    public string StatsTitle => chat.Chat.IsChannel ? "Статистика канала" : "Статистика чата";
    public string SourcesTitle => chat.Chat.Sources.Count > 1 ? $"Выгрузки · {chat.Chat.Sources.Count}" : "Выгрузка";

    /* Разделы медиа строками со счётчиками, как в «Информации» Telegram; пустые не показываются */
    public IReadOnlyList<SectionRow> SectionRows
    {
        get
        {
            var ix = chat.Chat.Index;
            var rows = new List<SectionRow>();
            void Add(int tab, string icon, int n, string one, string few, string many) { if (n > 0) rows.Add(new SectionRow(tab, Icon(icon), Plural.Of(n, one, few, many))); }
            Add(1, "IcImage", ix.Media(MediaSection.Photos).Count, "фотография", "фотографии", "фотографий");
            Add(2, "IcPlay", ix.Media(MediaSection.Videos).Count, "видео", "видео", "видео");
            Add(3, "IcFile", ix.Media(MediaSection.Files).Count, "файл", "файла", "файлов");
            Add(4, "IcMic", ix.Media(MediaSection.Voice).Count, "голосовое", "голосовых", "голосовых");
            Add(5, "IcMusic", ix.Media(MediaSection.Audio).Count, "аудиофайл", "аудиофайла", "аудиофайлов");
            Add(6, "IcLink", ix.Links.Count, "ссылка", "ссылки", "ссылок");
            Add(7, "IcPoll", ix.Media(MediaSection.Polls).Count, "опрос", "опроса", "опросов");
            Add(8, "IcStar", chat.Favorites.Count, "в избранном", "в избранном", "в избранном");
            return rows;
        }
    }

    public bool HasSections => SectionRows.Count > 0;

    /* Медиа плитками (макет, решение 33): значок и число крупно, подпись под ними; не больше трёх в ряду, плитки поделены
       по рядам поровну (7 → 3 + 2 + 2), чтобы в последнем ряду не было пустоты. Пятизначному числу третьей части панели мало:
       оно упирается в край, поэтому тогда по две */
    public IReadOnlyList<IReadOnlyList<SectionTile>> TileRows
    {
        get
        {
            var ix = chat.Chat.Index;
            var tiles = new List<SectionTile>();
            void Add(int tab, string icon, int n, string one, string few, string many)
            {
                if (n > 0) tiles.Add(new SectionTile(tab, Icon(icon), n.ToString("N0", Ru), Plural.Word(n, one, few, many), Plural.Of(n, one, few, many)));
            }
            Add(1, "IcImage", ix.Media(MediaSection.Photos).Count, "фото", "фото", "фото");
            Add(2, "IcPlay", ix.Media(MediaSection.Videos).Count, "видео", "видео", "видео");
            Add(3, "IcFile", ix.Media(MediaSection.Files).Count, "файл", "файла", "файлов");
            Add(4, "IcMic", ix.Media(MediaSection.Voice).Count, "голосовое", "голосовых", "голосовых");
            Add(5, "IcMusic", ix.Media(MediaSection.Audio).Count, "аудио", "аудио", "аудио");
            Add(6, "IcLink", ix.Links.Count, "ссылка", "ссылки", "ссылок");
            Add(7, "IcPoll", ix.Media(MediaSection.Polls).Count, "опрос", "опроса", "опросов");
            Add(8, "IcStar", chat.Favorites.Count, "в избранном", "в избранном", "в избранном");
            var rows = new List<IReadOnlyList<SectionTile>>();
            var inRow = tiles.Any(t => t.Count.Length > 5) ? 2 : 3;
            var nRows = (tiles.Count + inRow - 1) / inRow;
            for (int r = 0, at = 0; r < nRows; r++)
            {
                var k = tiles.Count / nRows + (r < tiles.Count % nRows ? 1 : 0);
                rows.Add(tiles.GetRange(at, k));
                at += k;
            }
            return rows;
        }
    }

    internal static Geometry? Icon(string key) =>
        Avalonia.Application.Current?.TryGetResource(key, null, out var g) == true ? g as Geometry : null;

    internal void Refresh() { sectionItems = null; OnPropertyChanged(string.Empty); }

    [RelayCommand] void OpenSection(int tab) => Tab = tab;
    [RelayCommand] void Back() => Tab = 0;

    static readonly MediaSection[] Sections =
        [MediaSection.Photos, MediaSection.Videos, MediaSection.Files, MediaSection.Voice, MediaSection.Audio, MediaSection.Links, MediaSection.Polls];

    /* Открытый раздел одним плоским списком: месяц, ряды фото по три, строки. Плоский - чтобы рисовать только видимое */
    public IReadOnlyList<object> SectionItems => sectionItems ??= MediaGroups.SelectMany(g => (IEnumerable<object>)
        [new SectionHead(g.Title), .. g.IsGrid ? g.Items.Cast<ThumbTile>().Chunk(3).Select(c => new ThumbRow(c)) : g.Items.Cast<object>()]).ToList();
    IReadOnlyList<object>? sectionItems;

    void SectionChanged() { sectionItems = null; OnPropertyChanged(nameof(SectionItems)); }

    /* Медиа выбранной вкладки по месяцам, свежие сверху */
    public IReadOnlyList<MediaGroup> MediaGroups
    {
        get
        {
            if (Tab is 0 or > 8) return [];
            if (Tab == 8)
                return chat.Favorites.Count == 0 ? [new MediaGroup(Views.Device.IsTouch ? "Из этого чата пока ничего нет: подержите сообщение, затем \"Ещё\"" : "Из этого чата пока ничего нет: Ctrl+D или меню сообщения", [])]
                    : [new MediaGroup("Из этого чата", chat.Favorites.Select(chat.Chat.FindById).OfType<Message>().OrderBy(m => m.Index)
                        .Select(m => (MediaTile)new RowTile(chat, m, $"{m.Author?.Name ?? chat.Chat.Name}: {m.Preview}", Dates.Day(m.Date) + m.Date.ToString(", HH:mm", Ru))).ToList())];
            var section = Sections[Tab - 1];
            if (section == MediaSection.Links)
                return chat.Chat.Index.Links.Reverse().GroupBy(l => (l.Message.Date.Year, l.Message.Date.Month))
                    .Select(g => new MediaGroup(MonthTitle(g.Key.Year, g.Key.Month),
                        g.Select(l => (MediaTile)new LinkTile(chat, l.Message, l.Url, l.Text)).ToList())).ToList();
            return chat.Chat.Index.Media(section).Reverse().Where(m => fileFilter == "all" || Gone.Contains(m) == (fileFilter == "gone")).GroupBy(m => (m.Date.Year, m.Date.Month))
                .Select(g => new MediaGroup(MonthTitle(g.Key.Year, g.Key.Month), g.Select(m => Tile(m, section)).ToList())).ToList();
        }
    }

    MediaTile Tile(Message m, MediaSection s) => s switch
    {
        MediaSection.Photos or MediaSection.Videos => new ThumbTile(chat, (MediaMessage)m),
        MediaSection.Polls => new RowTile(chat, m, ((PollMessage)m).Poll.Question, Plural.Votes(((PollMessage)m).Poll.TotalVoters)) { Icon = Icon("IcPoll") },
        MediaSection.Files when m is MediaMessage f => new RowTile(chat, m, f.FileName ?? f.KindTitle,
            Join(f.File.Size is { } size ? Plural.Size(size) : null, Date(m))) { Ext = Extension(f.FileName), MissingText = Why(f), CopyTitle = "Копировать имя файла" },
        MediaSection.Voice or MediaSection.Audio when m is MediaMessage a => new RowTile(chat, m,
            s == MediaSection.Voice ? a.Author?.Name ?? chat.Chat.Name : a.Preview.Split(" · ")[0],
            Join(a.DurationSeconds is { } d ? Duration.Format(d) : null, Date(m))) { Icon = Icon("IcPlay"), Round = true, MissingText = Why(a) },
        _ => new RowTile(chat, m, m.Preview, Date(m)),
    };

    /* В открытом разделе уже известно, у кого файла нет: диск второй раз не спрашиваем */
    string? Why(MediaMessage m) => Tab is >= 1 and <= 5 && !Gone.Contains(m) ? null : WhyGone(m);

    static string Date(Message m) => Dates.Day(m.Date) + m.Date.ToString(", HH:mm", Ru);
    static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));

    /* Расширение на значке файла, как в Telegram: «PDF», «DOCX»; без расширения — «FILE» */
    static string Extension(string? name)
    {
        var ext = Path.GetExtension(name ?? "").TrimStart('.').ToUpperInvariant();
        return ext.Length is > 0 and <= 4 ? ext : "FILE";
    }

    static string MonthTitle(int y, int m) => Ru.TextInfo.ToTitleCase(new DateTime(y, m, 1).ToString("MMMM yyyy", Ru));

    [RelayCommand]
    void OpenTile(MediaTile? t)
    {
        if (t is null) return;
        if (t is ThumbTile { Message: MediaMessage { Kind: MessageKind.Photo } photo }) { chat.Viewer = new MediaViewerViewModel(chat, photo); return; }
        chat.GoToMessage(t.Message.Index);
    }

    // ---- телефон: вкладки «Медиа» и «Участники» (решения 35, 36) ----

    /* Последние медиа под плитками: фото (6), видео (3), ссылки, файлы (по 3), голосовые (2); «Все N» открывает раздел */
    public IReadOnlyList<RecentGroup> RecentGroups
    {
        get
        {
            var ix = chat.Chat.Index;
            var list = new List<RecentGroup>();
            void Add(string title, int tab, MediaSection sec, int n)
            {
                var all = ix.Media(sec);
                if (all.Count == 0) return;
                list.Add(new RecentGroup(title, tab, $"Все {all.Count.ToString("N0", Ru)}", new MediaGroup(title, all.TakeLast(n).Reverse().Select(m => Tile(m, sec)).ToList())));
            }
            Add("Последние фото", 1, MediaSection.Photos, 6);
            Add("Видео", 2, MediaSection.Videos, 3);
            if (ix.Links.Count > 0)
                list.Add(new RecentGroup("Ссылки", 6, $"Все {ix.Links.Count.ToString("N0", Ru)}",
                    new MediaGroup("Ссылки", ix.Links.TakeLast(3).Reverse().Select(l => (MediaTile)new LinkTile(chat, l.Message, l.Url, l.Text)).ToList())));
            Add("Файлы", 3, MediaSection.Files, 3);
            Add("Голосовые", 4, MediaSection.Voice, 2);
            return list;
        }
    }

    public int MissingCount => chat.Chat.Messages.OfType<MediaMessage>().Count(m => m.File.IsMissing);
    public bool HasMissing => MissingCount > 0;
    public string MissingTitle => Plural.Of(MissingCount, "файл", "файла", "файлов") + " " + Plural.Word(MissingCount, "не выгружен", "не выгружены", "не выгружено");

    /* Участники: сортировка «больше пишут», «недавно писали», «по имени»; у каждого доля сообщений полоской */
    [ObservableProperty] public partial string PeopleSort { get; set; } = "count";
    partial void OnPeopleSortChanged(string value) => OnPropertyChanged(nameof(PeopleRanked));

    public IReadOnlyList<PersonShare> PeopleRanked
    {
        get
        {
            var ps = chat.Chat.Participants;
            var total = Math.Max(1, ps.Sum(p => p.MessageCount));
            var max = Math.Max(1, ps.Count == 0 ? 1 : ps.Max(p => p.MessageCount));
            IEnumerable<Participant> order = PeopleSort switch
            {
                "name" => ps.OrderBy(p => p.Name, StringComparer.Create(Ru, true)),
                "recent" => ps.OrderByDescending(p => p.Last),
                _ => ps.OrderByDescending(p => p.MessageCount),
            };
            return order.Select(p => new PersonShare(new PersonRow(p, p == chat.Me), (double)p.MessageCount / max,
                $"{p.MessageCount.ToString("N0", Ru)} · {Math.Round(100.0 * p.MessageCount / total)} %")).ToList();
        }
    }

    public bool IsSortCount => PeopleSort == "count";
    public bool IsSortRecent => PeopleSort == "recent";
    public bool IsSortName => PeopleSort == "name";
    public string? MeName => chat.Me is { } me ? "Вы — " + me.Name : null;
    public bool HasMe => chat.Me is not null;

    [RelayCommand] void SortPeople(string? key) { PeopleSort = key ?? "count"; OnPropertyChanged(nameof(IsSortCount)); OnPropertyChanged(nameof(IsSortRecent)); OnPropertyChanged(nameof(IsSortName)); }
    [RelayCommand] void PickMe(PersonRow? p) { if (p is not null) chat.SetMe(p.Person); }
    [RelayCommand] void ClearMe() => chat.SetMe(null);

    [RelayCommand] void ShowPerson(PersonRow? p) { if (p is not null) chat.Search.FilterBy(p.Person); }
    [RelayCommand] void SetMe(PersonRow? p) { if (p is not null) chat.SetMe(p.IsMe ? null : p.Person); }
}

public sealed record SourceRow(string Name, string Dates, string Count, IReadOnlyList<(double From, double To)> Segments);

public sealed record PersonRow(Participant Person, bool IsMe)
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    public string Name => IsMe ? Person.Name + " · я" : Person.Name;
    public Avatar Avatar => new(Person.Initials, Person.ColorIndex);
    public string Count => Person.MessageCount.ToString("N0", Ru);
    public string Period => Person.First is { } f && Person.Last is { } l ? Dates.Range(f, l, shortMonth: true, lastYear: false) : "";
    public string FirstName => Person.Name.Split(' ')[0];
}

/* Телефон, «Медиа»: последние из раздела и переход ко всем */
public sealed record RecentGroup(string Title, int Tab, string All, MediaGroup Group);

/* Телефон, «Участники»: строка с долей сообщений */
public sealed record PersonShare(PersonRow Row, double Bar, string Share);

/* Строки открытого раздела, кроме самих RowTile и LinkTile: заголовок месяца и ряд из трёх плиток */
public sealed record SectionHead(string Title);
public sealed record ThumbRow(IReadOnlyList<ThumbTile> Tiles);

public sealed record MediaGroup(string Title, IReadOnlyList<MediaTile> Items)
{
    /* Фото и видео — сеткой в три колонки, остальное — списком */
    public bool IsGrid => Items.Count > 0 && Items[0] is ThumbTile;
    public bool IsList => !IsGrid;
}

public abstract class MediaTile(ChatViewModel chat, Message message) : ObservableObject
{
    public ChatViewModel Chat { get; } = chat;
    public Message Message { get; } = message;
}

public sealed partial class ThumbTile(ChatViewModel chat, MediaMessage m) : MediaTile(chat, m), Teletome.App.Controls.ILazyLoad
{
    int load;   // 0 - не грузилось; номер загрузки, чтобы запоздавшая картинка не вернулась в уже спрятанную плитку
    [ObservableProperty] public partial Bitmap? Image { get; set; }
    public string? Badge => m.DurationSeconds is { } d && m.Kind != MessageKind.Photo ? Duration.Format(d) : null;
    public bool IsMissing => (m.Kind == MessageKind.Photo ? m.File : m.Thumbnail ?? m.File).IsMissing;
    /* Самого фото или видео нет, даже если миниатюра есть. Проверяется, когда плитку показывают */
    public string? GoneText => (why ??= new Lazy<string?>(() => Chat.Info.WhyGone(m))).Value;
    public bool IsGone => GoneText is not null;
    Lazy<string?>? why;
    /* Значок на месте невыгруженного файла: у видео — «воспроизвести», у фото — картинка */
    public Avalonia.Media.Geometry? MissingIcon =>
        Avalonia.Application.Current is { } app && app.TryGetResource(m.Kind == MessageKind.Photo ? "IcImage" : "IcPlay", null, out var g) ? g as Avalonia.Media.Geometry : null;

    public async void EnsureLoaded()
    {
        if (load != 0) return;
        var mine = load = ++Teletome.App.Controls.Lazy.Counter;
        var image = await Chat.Images.LoadAsync(Chat.Chat, m.Kind == MessageKind.Photo ? m.File : m.Thumbnail, 240);
        if (load == mine) Image = image;
    }

    public void Release() { load = 0; Image = null; }
}

public sealed class RowTile(ChatViewModel chat, Message m, string title, string subtitle) : MediaTile(chat, m)
{
    public string Title { get; } = title.Replace('\n', ' ');
    public string Subtitle { get; } = subtitle;
    /* Значок слева: расширение файла на цветной плашке или знак (воспроизвести, опрос); круглый — у звука */
    public string? Ext { get; init; }
    public Geometry? Icon { get; init; }
    public bool Round { get; init; }
    public bool HasBadge => Ext is not null || Icon is not null;
    public bool HasExt => Ext is not null;
    public bool HasIcon => Icon is not null;
    /* Почему файла нет; null - он на месте */
    public string? MissingText { get; init; }
    public bool IsMissing => MissingText is not null;
    public string CopyTitle { get; init; } = "Копировать текст";
    public Avalonia.CornerRadius Corner => Round ? new(20) : new(8);
}

public sealed record SectionRow(int Tab, Geometry? Icon, string Text);

/* Плитка медиа в «Информации»: число и подпись к нему; Tip — для подсказки «14 фотографий» */
public sealed record SectionTile(int Tab, Geometry? Icon, string Count, string Label, string Tip);

public sealed class LinkTile(ChatViewModel chat, Message m, string url, string text) : MediaTile(chat, m)
{
    public string Url { get; } = url;
    public string Text { get; } = text == url ? Host(url) : text;
    public string Domain => Host(Url);
    static string Host(string u) => Uri.TryCreate(u, UriKind.Absolute, out var x) ? x.Host.Replace("www.", "") : u;
}

/* Просмотр фото на весь экран: листание по всем фото чата, подпись, автор и дата */
public sealed partial class MediaViewerViewModel : ViewModelBase
{
    /* Формат даты сменился — подпись пересчитывается */
    internal void Refresh() => OnPropertyChanged(nameof(Info));

    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly ChatViewModel chat;
    readonly IReadOnlyList<Message> photos;

    public MediaViewerViewModel(ChatViewModel chat, MediaMessage start)
    {
        this.chat = chat;
        photos = chat.Chat.Index.Media(MediaSection.Photos);
        Index = Math.Max(0, photos.ToList().IndexOf(start));
        _ = LoadAsync();
    }

    [ObservableProperty] public partial int Index { get; set; }
    [ObservableProperty] public partial Bitmap? Image { get; set; }

    MediaMessage Current => (MediaMessage)photos[Index];
    public string Author => Current.Author?.Name ?? chat.Chat.Name;
    public string Info => $"{Dates.Day(Current.Date)}{Current.Date.ToString(", HH:mm", Ru)} · {Index + 1} из {photos.Count}";
    public string Caption => Current.Text.Plain;
    public bool HasCaption => !Current.Text.IsEmpty;
    public bool IsMissing => Current.File.IsMissing;

    partial void OnIndexChanged(int value)
    {
        OnPropertyChanged(nameof(Author));
        OnPropertyChanged(nameof(Info));
        OnPropertyChanged(nameof(Caption));
        OnPropertyChanged(nameof(HasCaption));
        OnPropertyChanged(nameof(IsMissing));
        _ = LoadAsync();
    }

    async Task LoadAsync()
    {
        var at = Index;
        Image = null;
        var img = await chat.Images.LoadAsync(chat.Chat, Current.File, 1600);
        if (at == Index) Image = img;
    }

    [RelayCommand] void Previous() { if (Index > 0) Index--; }
    [RelayCommand] void Next() { if (Index < photos.Count - 1) Index++; }
    [RelayCommand] void Close() => chat.Viewer = null;

    [RelayCommand]
    void ShowInChat()
    {
        chat.Viewer = null;
        chat.GoToMessage(Current.Index);
    }

    [RelayCommand]
    async Task OpenExternal()
    {
        await chat.OpenExternalAsync(Current.File);
    }
}

/* Встроенный плеер видео поверх ленты: кадры, кнопка, полоса времени, «открыть системным плеером» */
public sealed partial class VideoViewerViewModel : ViewModelBase
{
    /* Формат даты сменился — подпись пересчитывается */
    internal void Refresh() => OnPropertyChanged(nameof(Info));

    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly ChatViewModel chat;

    public VideoViewerViewModel(ChatViewModel chat, MediaMessage message)
    {
        this.chat = chat;
        Message = message;
        chat.Player.Play(chat.Chat, message, video: true, loop: message.Kind == MessageKind.Animation);
    }

    public MediaMessage Message { get; }
    public Teletome.App.Services.Player Player => chat.Player;
    public bool IsRound => Message.Kind == MessageKind.VideoNote;
    public string Author => Message.Author?.Name ?? chat.Chat.Name;
    public string Info => Dates.Day(Message.Date) + Message.Date.ToString(", HH:mm", Ru) + (Message.FileName is { } f ? " · " + f : "");
    public string Caption => Message.Text.Plain;
    public bool HasCaption => !Message.Text.IsEmpty;

    [RelayCommand] void Toggle() => chat.Player.Toggle();
    [RelayCommand] void Close() => chat.Video = null;
    [RelayCommand] void Seek(double position) => chat.Player.Seek(position);

    [RelayCommand]
    async Task OpenExternal()
    {
        chat.Player.Stop();
        chat.Video = null;
        await chat.OpenExternalAsync(Message.File);
    }

    [RelayCommand]
    void ShowInChat()
    {
        chat.Video = null;
        chat.GoToMessage(Message.Index);
    }
}

/* Формат даты из настроек (решение 28): «1 декабря 2026», «01.12.2026» или «2026-12-01». Им пишутся даты в «Информации»,
   разделах медиа, поиске, карточке участника и просмотре */
public static class Dates
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    public static DateFormat Mode { get; set; } = DateFormat.Long;

    public static string Day(DateTime d, bool shortMonth = false, bool year = true) => Mode switch
    {
        DateFormat.Short => d.ToString("dd.MM.yyyy", Ru),
        DateFormat.Iso => d.ToString("yyyy-MM-dd", Ru),
        _ => d.ToString(shortMonth ? (year ? "d MMM yyyy" : "d MMM") : (year ? "d MMMM yyyy" : "d MMMM"), Ru),
    };

    /* «1 сентября — 1 декабря 2026»: год один раз, если он общий; в числовых форматах — даты целиком */
    public static string Range(DateTime a, DateTime b, bool shortMonth = false, bool lastYear = true) => Mode == DateFormat.Long
        ? $"{Day(a, shortMonth, a.Year != b.Year)} — {Day(b, shortMonth, lastYear || a.Year != b.Year)}"
        : $"{Day(a)} — {Day(b)}";
}
