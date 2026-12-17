using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Teletome.App.Services;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.ViewModels;

/* Вопрос про распакованный архив: заголовок, что занимает место, пояснение и надписи на кнопках (Keep - null, если нечего оставлять) */
public sealed record UnpackedQuestion(string Title, string Text, string Hint, string Delete, string? Keep)
{
    public bool HasKeep => Keep is not null;
}

/* Оболочка: открытые и недавние чаты, текущий чат, загрузка, ошибки, настройки, справка */
public sealed partial class MainViewModel : ViewModelBase
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    readonly SettingsStore store;
    readonly List<ChatViewModel> open = [];

    public MainViewModel(SettingsStore store, IPlatform platform)
    {
        this.store = store;
        Platform = platform;
        Settings = store.Load();
        Error = store.LoadProblem;
        Images = new ImageCache();
        Player = new Player();
        if (Player.Available) ImageCache.ReactionFrames = Player.FirstFrameAsync;
        Library = new LibraryStore(store.DirectoryPath);
        Sidebar = new SidebarViewModel(this);
        Favorites = new FavoritesViewModel(this);
        SettingsPage = new SettingsViewModel(this);
        Library.Load(FromRecent);
        if (Library.TakeProblem() is { } problem) Error ??= problem;
        Tidy();
        Sidebar.Rebuild();
    }

    public AppSettings Settings { get; }
    public IPlatform Platform { get; }
    public ImageCache Images { get; }
    public Player Player { get; }
    public SettingsViewModel SettingsPage { get; }
    [ObservableProperty] public partial ChatViewModel? Current { get; set; }
    [ObservableProperty] public partial bool IsInfoOpen { get; set; } = true;
    [ObservableProperty] public partial bool IsSettingsOpen { get; set; }
    [ObservableProperty] public partial bool IsHelpOpen { get; set; }
    [ObservableProperty] public partial bool IsLoading { get; set; }

    /* Загрузка: что открывается, ход словами, доля 0…1 (меньше нуля - неизвестна) и пояснение под ней */
    [ObservableProperty] public partial string LoadTitle { get; set; } = "";
    [ObservableProperty] public partial string LoadText { get; set; } = "";
    [ObservableProperty] public partial string? LoadHint { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(LoadPercent))] public partial double LoadProgress { get; set; } = -1;
    public string LoadPercent => LoadProgress < 0 ? "" : $"{Math.Floor(LoadProgress * 100):0} %";
    [ObservableProperty] public partial bool CanCancelLoad { get; set; }
    CancellationTokenSource? loading;

    [RelayCommand] void CancelLoad() { CanCancelLoad = false; LoadText = "Останавливаю…"; loading?.Cancel(); }
    [ObservableProperty] public partial string? Error { get; set; }

    /* Боковое меню (≡) */
    [ObservableProperty] public partial bool IsMenuOpen { get; set; }

    /* Вопрос «Это тот же чат — склеить?»: текст и ответ (true — склеить, false — отдельно) */
    [ObservableProperty] public partial string? MergeQuestion { get; set; }
    TaskCompletionSource<bool>? mergeAnswer;

    [RelayCommand] void AnswerMerge(string? yes) { MergeQuestion = null; mergeAnswer?.TrySetResult(yes == "yes"); }

    /* Вопрос «Открыть файл в другой программе?»: имя файла и ответ */
    [ObservableProperty] public partial string? OpenQuestion { get; set; }
    TaskCompletionSource<bool>? openAnswer;

    internal Task<bool> ConfirmOpenAsync(string name)
    {
        openAnswer?.TrySetResult(false);
        openAnswer = new TaskCompletionSource<bool>();
        OpenQuestion = $"«{name}» откроется в программе, которая открывает такие файлы в системе.";
        return openAnswer.Task;
    }

    /* Вопрос перед удалением распакованного архива; ответ: "delete" - удалить файлы, "keep" - оставить, null - передумали */
    [ObservableProperty] public partial UnpackedQuestion? Unpacked { get; set; }
    TaskCompletionSource<string?>? unpackedAnswer;

    Task<string?> AskUnpackedAsync(UnpackedQuestion q)
    {
        unpackedAnswer?.TrySetResult(null);
        unpackedAnswer = new TaskCompletionSource<string?>();
        Unpacked = q;
        return unpackedAnswer.Task;
    }

    [RelayCommand] void AnswerUnpacked(string? answer) { Unpacked = null; unpackedAnswer?.TrySetResult(string.IsNullOrEmpty(answer) ? null : answer); }

    [RelayCommand] void AnswerOpen(string? yes) { OpenQuestion = null; openAnswer?.TrySetResult(yes == "yes"); }
    [RelayCommand] void ToggleMenu() => IsMenuOpen = !IsMenuOpen;

    /* Список чатов свёрнут в полоску кнопкой «<<»; при крупном масштабе он сворачивается и сам (решает MainView) */
    [ObservableProperty] public partial bool IsSideCollapsed { get; set; }
    [RelayCommand] void ToggleSide() => IsSideCollapsed = !IsSideCollapsed;

    /* Пункт меню выполняет действие и закрывает меню */
    [RelayCommand]
    async Task Menu(string? what)
    {
        IsMenuOpen = false;
        switch (what)
        {
            case "folder": await OpenFolder(); break;
            case "zip": await OpenArchive(); break;
            case "add": await AddExport(); break;
            case "stats": if (Current is { } c) { c.IsStatsOpen = true; PhoneTab = 3; } break;
            case "save": await SaveSession(); break;
            case "session": await OpenSession(); break;
            case "demo": await OpenDemo(); break;
            case "theme": SettingsPage.ThemeIndex = SettingsPage.ThemeIndex == 2 ? 1 : 2; break;
            case "settings": IsSettingsOpen = true; break;
            case "help": IsHelpOpen = true; break;
        }
    }

    /* Телефон: раздел внизу (0 — лента, 1 — медиа, 2 — участники, 3 — статистика, 4 — «Информация» из меню ⋮); на компьютере не используется */
    [ObservableProperty] public partial int PhoneTab { get; set; }

    public bool HasChat => Current is not null;

    partial void OnCurrentChanged(ChatViewModel? oldValue, ChatViewModel? newValue)
    {
        if (oldValue is not null) { oldValue.PropertyChanged -= OnChat; oldValue.Search.PropertyChanged -= OnChatSearch; }
        if (newValue is not null) { newValue.PropertyChanged += OnChat; newValue.Search.PropertyChanged += OnChatSearch; }
        if (oldValue is not null) { oldValue.Video = null; oldValue.AutoPlay(null); Player.Stop(); }   // и кружок, игравший сам в прежнем чате
        OnPropertyChanged(nameof(HasChat));
        if (newValue is not null) IsFavoritesOpen = false;
        Sidebar.Rebuild();
        PhoneTab = 0;
    }

    /* Телефон: действие из «Медиа» или «Участников» (фото, видео, «только его сообщения», статистика) открывает свой экран —
       иначе оно случилось бы в скрытой ленте */
    void OnChat(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (Current is not { } c) return;
        if (e.PropertyName is nameof(ChatViewModel.Viewer) && c.Viewer is not null && PhoneTab is 1 or 2 or 4) PhoneTab = 0;
        else if (e.PropertyName is nameof(ChatViewModel.Video) && c.Video is not null && PhoneTab is 1 or 2 or 4) PhoneTab = 0;
        else if (e.PropertyName is nameof(ChatViewModel.IsStatsOpen)) { if (c.IsStatsOpen) PhoneTab = 3; else if (PhoneTab == 3) PhoneTab = 0; }
        else if (e.PropertyName is nameof(ChatViewModel.ScrollTarget) && PhoneTab is 1 or 2 or 4) PhoneTab = 0;
    }

    void OnChatSearch(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SearchViewModel.IsOpen) && Current?.Search.IsOpen == true && PhoneTab is 1 or 2 or 4) PhoneTab = 0;
    }

    partial void OnPhoneTabChanged(int value)
    {
        if (Current is null) return;
        if (value is 1 or 2) Current.Info.Tab = 0;   // нижняя вкладка открывается с начала, без раздела или карточки внутри
        if (value != 0) Current.AutoPlay(null);            // лента скрыта — кружок не играет
        Current.IsStatsOpen = value == 3;
    }

    // ---- открыть ----

    [RelayCommand]
    async Task OpenFolder()
    {
        try { await OpenStoragesAsync(await Platform.PickFoldersAsync()); }
        catch (ExportException e) { Error = e.Message; }
    }

    [RelayCommand]
    async Task OpenArchive()
    {
        var picked = await Platform.PickArchivesAsync();
        if (picked.Count == 0) return;
        await LoadAsync(picked[0].Name, (progress, ct) => OpenAllAsync(picked, a => a.OpenAsync(progress, ct)));
    }

    // ---- сессия .teletome ----

    [RelayCommand]
    async Task SaveSession()
    {
        if (Current is not { } vm) return;
        var paths = vm.Chat.Sources.Select(x => x.Location).ToList();
        if (paths.Any(p => p.StartsWith("demo:", StringComparison.Ordinal))) { Error = "Сессию демо-чата сохранить нельзя — откройте свой экспорт"; return; }
        // Выгрузку, выбранную через систему телефона (content://), по пути из сессии потом не открыть — честно говорим сразу
        if (!await Task.Run(() => paths.All(ChatLoader.CanOpen)))
        {
            Error = "Сессию можно сохранить для выгрузки, открытой из папки или архива на диске. Выгрузку, выбранную через систему телефона, " +
                    "откройте заново — место в ленте Teletome запомнит сам";
            return;
        }
        try
        {
            if (await Platform.PickSaveAsync("Сохранить сессию", vm.Chat.Name, Session.Extension) is not { } target) return;
            await using (target.Stream) SessionFile.Write(target.Stream, vm.ToSession(paths));
            Error = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Сессия не сохранилась: " + e.Message; }
    }

    [RelayCommand]
    async Task OpenSession()
    {
        try
        {
            if (await Platform.PickOpenAsync("Открыть сессию", Session.Extension) is not { } source) return;
            Session s;
            await using (source.Stream) s = SessionFile.Read(source.Stream);
            await OpenSessionAsync(s, source.Path);
        }
        catch (SessionException e) { Error = e.Message; }
    }

    /* Сессия применяется только к чату, который открылся именно сейчас (или уже был открыт из тех же выгрузок):
       при ошибке загрузки другие открытые чаты не трогаются */
    public async Task OpenSessionAsync(Session s, string? sessionPath)
    {
        var paths = sessionPath is null ? s.Paths : SessionFile.Resolve(s, sessionPath);
        var missing = await Task.Run(() => paths.Where(p => !ChatLoader.CanOpen(p)).ToList());
        if (missing.Count > 0) { Error = "Выгрузка из сессии не найдена: " + string.Join(", ", missing); return; }
        if (open.FirstOrDefault(o => o.Chat.Sources.Select(x => x.Location).SequenceEqual(paths)) is { } already) { Current = already; already.Apply(s); return; }
        if (await OpenPathsAsync(paths, s.AnchorMessageId, allowSession: false) is { } vm && (s.ChatId is null || vm.Chat.Id == s.ChatId)) vm.Apply(s);
    }

    /* Добавить к открытому чату ещё выгрузку (другой период, с телефона): склеенный чат открывается из всех источников, а
       место в ленте, поиск и «кто я» переносятся. Прежний чат закрывается только после успешной загрузки */
    [RelayCommand]
    async Task AddExport()
    {
        if (Current is not { } vm) return;
        var paths = vm.Chat.Sources.Select(s => s.Location).ToList();
        if (!await Task.Run(() => paths.All(ChatLoader.CanOpen)))
        {
            Error = "Добавить выгрузку можно к чату, открытому из папки или архива на диске";
            return;
        }
        IReadOnlyList<IExportStorage> picked;
        try { picked = await Platform.PickFoldersAsync(); }
        catch (ExportException e) { Error = e.Message; return; }
        if (picked.Count == 0) return;
        var added = picked.Select(p => p.Location).ToList();
        foreach (var p in picked) p.Dispose();
        await MergeInto(vm, [.. paths, .. added.Where(a => !paths.Contains(a))]);
    }

    /* Склеенный чат или null, если склейка не удалась (прежний чат тогда остаётся как был) */
    async Task<ChatViewModel?> MergeInto(ChatViewModel old, IReadOnlyList<string> allPaths)
    {
        var state = old.ToSession(old.Chat.Sources.Select(x => x.Location).ToList());
        var merged = await OpenPathsAsync(allPaths, state.AnchorMessageId, allowSession: false, replacing: old);
        merged?.Apply(state);
        return merged;
    }

    /* Демо: синтетический групповой чат внутри приложения — посмотреть без своего экспорта (сайт, преподаватель) */
    [RelayCommand]
    async Task OpenDemo()
    {
        if (open.FirstOrDefault(o => o.Chat.Sources[0].Location == "demo:") is { } already) { Current = already; return; }
        await using var res = typeof(MainViewModel).Assembly.GetManifestResourceStream("demo.zip");
        if (res is null) { Error = "Демо-чат не найден в сборке"; return; }
        var copy = new MemoryStream();
        await res.CopyToAsync(copy);
        copy.Position = 0;
        await OpenStoragesAsync([new ZipStorage(copy, "Демо", "demo:")], remember: false);
    }

    /* Пути из командной строки, недавних и перетаскивания. Несколько путей — один чат из нескольких выгрузок.
       Возвращает открытый чат или null (ошибка — в Error) */
    public async Task<ChatViewModel?> OpenPathsAsync(IReadOnlyList<string> paths, int? anchor = null, bool allowSession = true, ChatViewModel? replacing = null)
    {
        // Файл сессии из командной строки или «Открыть с помощью» (но не из самой сессии — иначе цикл)
        if (allowSession && paths.Count == 1 && paths[0].EndsWith(Session.Extension, StringComparison.OrdinalIgnoreCase) && File.Exists(paths[0]))
        {
            try { await OpenSessionAsync(SessionFile.Load(paths[0]), paths[0]); }
            catch (SessionException e) { Error = e.Message; }
            return Current;
        }
        if (paths.Count == 0) return null;
        return await LoadAsync(Path.GetFileName(paths[0].TrimEnd('/', '\\')),
            (progress, ct) => OpenAllAsync(paths, p => Task.FromResult(ChatLoader.OpenStorage(p, progress, ct))), anchor, paths, replacing: replacing);
    }

    /* Открыть все выгрузки; если одна не открылась, уже открытые закрываются */
    static async Task<IReadOnlyList<IExportStorage>> OpenAllAsync<T>(IEnumerable<T> items, Func<T, Task<IExportStorage>> open)
    {
        var storages = new List<IExportStorage>();
        try
        {
            foreach (var i in items) storages.Add(await open(i));
            return storages;
        }
        catch { foreach (var s in storages) s.Dispose(); throw; }
    }

    Task<ChatViewModel?> OpenStoragesAsync(IReadOnlyList<IExportStorage> storages, bool remember = true) =>
        storages.Count == 0 ? Task.FromResult<ChatViewModel?>(null) : LoadAsync(storages[0].DisplayName, (_, _) => Task.FromResult(storages), remember: remember);

    sealed class UiProgress(Action<UnpackProgress> report) : IProgress<UnpackProgress>
    {
        public void Report(UnpackProgress value) => Avalonia.Threading.Dispatcher.UIThread.Post(() => report(value));
    }

    /* Открыть выгрузки и прочитать чат с окном загрузки. Открытие идёт в фоне: архив .7z в первый раз распаковывается */
    async Task<ChatViewModel?> LoadAsync(string title, Func<IProgress<UnpackProgress>, CancellationToken, Task<IReadOnlyList<IExportStorage>>> openAll,
        int? anchor = null, IReadOnlyList<string>? paths = null, bool remember = true, ChatViewModel? replacing = null)
    {
        if (loading is not null) return null;   // уже что-то открывается (например, перетащили второй архив поверх окна загрузки)
        Error = null;
        using var cts = new CancellationTokenSource();
        loading = cts;
        LoadProgress = -1;
        LoadTitle = title;
        LoadText = "Открываю…";
        LoadHint = null;
        CanCancelLoad = true;
        IsLoading = true;
        IReadOnlyList<IExportStorage> storages = [];
        var owned = true;   // хранилища ещё наши: при ошибке или отмене закрыть
        try
        {
            var progress = new UiProgress(p =>
            {
                if (cts.IsCancellationRequested || loading != cts) return;
                LoadProgress = p.Fraction;
                LoadText = p.Done < p.Total ? $"Распаковываю: {Plural.Size(p.Done)} из {Plural.Size(p.Total)}" : "Читаю сообщения…";
                LoadHint = "Архив распаковывается один раз, потом чат будет открываться сразу";
            });
            storages = await Task.Run(() => openAll(progress, cts.Token), cts.Token);
            var loader = new ChatLoader();
            loader.ProgressChanged += (_, p) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (cts.IsCancellationRequested || loading != cts) return;
                LoadProgress = p.Fraction ?? -1;
                LoadText = $"Прочитано {Plural.Messages(p.Messages)}";
                LoadHint = null;
            });
            // Несколько выгрузок одного чата склеиваются в один (Chat.Sources); хранилища переходят чату
            var chat = await Task.Run(() => loader.LoadManyAsync(storages, cts.Token), cts.Token);
            owned = false;
            CanCancelLoad = false;   // дальше отменять нечего; loading остаётся занят, чтобы второе открытие не вклинилось
            // Открыли выгрузку чата, который уже открыт, — предложить склеить (если обе лежат на диске и их можно переоткрыть)
            if (replacing is null && open.FirstOrDefault(o => SameChat(o.Chat, chat)) is { } same)
            {
                var oldPaths = same.Chat.Sources.Select(x => x.Location).ToList();
                var newPaths = chat.Sources.Select(x => x.Location).ToList();
                var local = await Task.Run(() => oldPaths.Concat(newPaths).All(ChatLoader.CanOpen));
                if (local && !newPaths.All(oldPaths.Contains))
                {
                    IsLoading = false;
                    mergeAnswer = new TaskCompletionSource<bool>();
                    MergeQuestion = $"Это тот же чат «{chat.Name}», что уже открыт ({same.Chat.Sources.Count} {(same.Chat.Sources.Count == 1 ? "выгрузка" : "выгрузки")}, " +
                                    $"{same.Chat.First:d MMM yyyy} — {same.Chat.Last:d MMM yyyy}). Новая выгрузка — {chat.First:d MMM yyyy} — {chat.Last:d MMM yyyy}. Склеить их в одну ленту?";
                    if (await mergeAnswer.Task)
                    {
                        chat.Dispose();
                        loading = null;
                        return await MergeInto(same, [.. oldPaths, .. newPaths.Where(p => !oldPaths.Contains(p))]);
                    }
                }
            }
            // Лента из десятков тысяч строк собирается в фоне: окно загрузки при этом не замирает
            IsLoading = true;
            LoadText = "Собираю ленту…";
            var me = Settings.Me.GetValueOrDefault(KeyOf(chat));
            var vm = await Task.Run(() => new ChatViewModel(chat, Settings, Images, Platform, me, Player) { Confirm = ConfirmOpenAsync });
            vm.ToggleFavorite = m => ToggleFavoriteAsync(vm, m);
            vm.AddFavorites = list => AddFavoritesAsync(vm, list);
            if (replacing is not null)
            {
                // Склейка удалась — только теперь закрываем прежний чат
                var at = open.IndexOf(replacing);
                open.Remove(replacing);
                replacing.Dispose();
                open.Insert(Math.Max(0, at), vm);
            }
            else open.Add(vm);
            Current = vm;
            // Архив запоминается путём, по которому его потом можно найти: обычно это сам .7z, иначе папка копии
            if (remember) Remember(vm, paths is null ? chat.Sources.Select(x => x.Location).ToList() : paths.Select((p, i) => storages[i] is UnpackedStorage u ? u.Location : p).ToList());
            MarkFavorites(vm);
            ShowLook(vm);
            Sidebar.Rebuild();
            if (anchor is { } a && chat.FindById(a) is { } m) vm.GoToMessage(m.Index, remember: false);
            else vm.GoToMessage(chat.Messages.Count - 1, remember: false);
            // Настройка «Всегда сохранять копию»: после того, как это окно загрузки закроется
            if (remember && Settings.AlwaysSaveCopy) Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = SaveCopyAsync(vm.LibraryKey, vm));
            return vm;
        }
        catch (OperationCanceledException) { }   // остановили сами - это не ошибка
        catch (ExportException e) { Error = e.Message; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Не удалось прочитать выгрузку: " + e.Message; }
        finally
        {
            if (owned) foreach (var s in storages) s.Dispose();
            if (loading == cts) loading = null;
            IsLoading = false;
        }
        return null;
    }

    /* Один чат — как в библиотеке: номер и семейство вида (личный, группа, канал), без номера — название и вид */
    static bool SameChat(Chat a, Chat b) => a.Id is { } x && b.Id is { } y ? x == y && Family(a.Kind) == Family(b.Kind) : a.Name == b.Name && a.Kind == b.Kind;

    static int Family(ChatKind k) => k switch
    {
        ChatKind.PrivateChannel or ChatKind.PublicChannel => 1,
        ChatKind.PrivateGroup or ChatKind.PrivateSupergroup or ChatKind.PublicSupergroup => 2,
        ChatKind.Unknown => 0,
        _ => 3 + (int)k,
    };

    static string KeyOf(Chat chat) => chat.Id?.ToString(CultureInfo.InvariantCulture) ?? "name:" + chat.Name;

    public void SaveAll()
    {
        foreach (var vm in open) SaveAnchor(vm);
        Save();
    }

    public void Save()
    {
        try { store.Save(Settings); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Настройки не сохранились: " + e.Message; }
    }

    /* Формат даты сменился: «Информация» открытых чатов пересчитывает подписи */
    internal void RefreshDates() { foreach (var vm in open) { vm.Info.Refresh(); vm.Search.Refresh(); vm.Viewer?.Refresh(); vm.Video?.Refresh(); } }

    /* Параметры поиска сменились — открытые поиски пересчитываются по новым правилам */
    internal void RefreshSearch() { foreach (var vm in open) vm.Search.Refresh(); }

    // ---- панели ----

    [RelayCommand] void ToggleInfo() => IsInfoOpen = !IsInfoOpen;
    [RelayCommand] void OpenSettings() => IsSettingsOpen = true;
    partial void OnIsSettingsOpenChanged(bool value) { if (value) SettingsPage.RefreshUnpacked(); }
    [RelayCommand] void CloseSettings() { IsSettingsOpen = false; Save(); }
    [RelayCommand] void OpenHelp() => IsHelpOpen = true;
    [RelayCommand] void CloseHelp() => IsHelpOpen = false;
    [RelayCommand] void DismissError() => Error = null;

    /* Esc: закрыть то, что сверху */
    public bool Escape()
    {
        if (IsMenuOpen) { IsMenuOpen = false; return true; }
        if (MergeQuestion is not null) { AnswerMerge("no"); return true; }
        if (OpenQuestion is not null) { AnswerOpen("no"); return true; }
        if (Unpacked is not null) { AnswerUnpacked(null); return true; }
        if (IsLoading) { if (CanCancelLoad) CancelLoad(); return true; }
        if (Look is not null) { Look = null; return true; }
        if (Sidebar.Move is not null) { Sidebar.Move = null; return true; }
        if (IsFavoritesOpen && !IsHelpOpen && !IsSettingsOpen) { if (Favorites.Query.Length > 0) Favorites.Query = ""; else IsFavoritesOpen = false; return true; }
        if (Current?.Viewer is not null) { Current.Viewer = null; return true; }
        if (Current?.Video is not null) { Current.Video = null; return true; }
        if (Current is { IsStatsOpen: true, Stats.IsFilterOpen: true }) { Current.Stats.IsFilterOpen = false; return true; }   // сначала свернуть фильтры
        if (Current?.IsStatsOpen == true) { Current.IsStatsOpen = false; PhoneTab = 0; return true; }
        if (IsHelpOpen) { IsHelpOpen = false; return true; }
        if (IsSettingsOpen) { CloseSettings(); return true; }
        if (Current?.Calendar.IsOpen == true) { Current.Calendar.IsOpen = false; return true; }
        if (Current?.Search.IsOpen == true) { Current.Search.CloseCommand.Execute(null); return true; }
        if (Error is not null) { Error = null; return true; }
        return false;
    }
}

/* Настройки по разделам макета: вид, лента, поиск, медиа и файлы, история. Всё сохраняется сразу */
public sealed partial class SettingsViewModel : ViewModelBase
{
    readonly MainViewModel main;

    public SettingsViewModel(MainViewModel main)
    {
        this.main = main;
        main.Platform.SaveFolder = main.Settings.SaveFolder;
        main.Player.Rate = (float)main.Settings.VoiceSpeed;
        Dates.Mode = main.Settings.DateFormat;
    }

    public static event Action<ThemeMode>? ThemeChanged;

    /* Масштаб, размер текста, узор и скрытый текст — сразу во всех открытых экранах */
    public static event Action<AppSettings>? DisplayChanged;

    public static readonly int[] Zooms = [80, 90, 100, 110, 125, 150];
    static readonly int[] TextScales = [93, 100, 113, 127];
    static readonly double[] Speeds = [1, 1.5, 2];

    AppSettings S => main.Settings;
    void Display() { DisplayChanged?.Invoke(S); main.Save(); }

    public int ThemeIndex
    {
        get => (int)S.Theme;
        set { S.Theme = (ThemeMode)value; OnPropertyChanged(); ThemeChanged?.Invoke(S.Theme); main.Save(); }
    }

    /* Номер масштаба в Zooms; шаг Ctrl + «+» / «−» — через StepZoom */
    public int ZoomIndex
    {
        get { var i = Array.IndexOf(Zooms, S.Zoom); return i < 0 ? 2 : i; }
        set { S.Zoom = Zooms[Math.Clamp(value, 0, Zooms.Length - 1)]; OnPropertyChanged(); Display(); }
    }

    /* d: +1, −1 или 0 (вернуть 100 %); возвращает новый масштаб или null, если он не изменился */
    public int? StepZoom(int d)
    {
        var i = d == 0 ? 2 : Math.Clamp(ZoomIndex + d, 0, Zooms.Length - 1);
        if (Zooms[i] == S.Zoom) return null;
        ZoomIndex = i;
        return S.Zoom;
    }

    public int TextScaleIndex
    {
        get { var i = Array.IndexOf(TextScales, S.TextScale); return i >= 0 ? i : S.TextScale < 100 ? 0 : S.TextScale > 113 ? 3 : S.TextScale > 100 ? 2 : 1; }
        set { S.TextScale = TextScales[Math.Clamp(value, 0, TextScales.Length - 1)]; OnPropertyChanged(); Display(); }
    }

    public bool Time24 { get => S.Time24; set { S.Time24 = value; OnPropertyChanged(); main.Save(); } }

    /* 0 — «1 декабря 2026», 1 — «01.12.2026», 2 — «2026-12-01»; меняется сразу во всех открытых чатах */
    public int DateFormatIndex
    {
        get => (int)S.DateFormat;
        set { S.DateFormat = (DateFormat)Math.Clamp(value, 0, 2); Dates.Mode = S.DateFormat; OnPropertyChanged(); main.RefreshDates(); main.Save(); }
    }
    public bool Wallpaper { get => S.Wallpaper; set { S.Wallpaper = value; OnPropertyChanged(); Display(); } }
    public bool OpenLast { get => S.OpenLast; set { S.OpenLast = value; OnPropertyChanged(); main.Save(); } }
    public bool ShowSpoilers { get => S.ShowSpoilers; set { S.ShowSpoilers = value; OnPropertyChanged(); Display(); } }
    public bool SearchFoldYo { get => S.SearchFoldYo; set { S.SearchFoldYo = value; OnPropertyChanged(); main.RefreshSearch(); main.Save(); } }
    public bool SearchWordForms { get => S.SearchWordForms; set { S.SearchWordForms = value; OnPropertyChanged(); main.RefreshSearch(); main.Save(); } }
    public bool SearchMatchCase { get => S.SearchMatchCase; set { S.SearchMatchCase = value; OnPropertyChanged(); main.RefreshSearch(); main.Save(); } }
    public bool RememberRecent { get => S.RememberRecent; set { S.RememberRecent = value; OnPropertyChanged(); main.Save(); } }
    public bool ConfirmOpen { get => S.ConfirmOpen; set { S.ConfirmOpen = value; OnPropertyChanged(); main.Save(); } }
    public bool Autoplay { get => S.Autoplay; set { S.Autoplay = value; OnPropertyChanged(); if (!value) main.Current?.AutoPlay(null); main.Save(); } }

    public int SpeedIndex
    {
        get { var i = Array.IndexOf(Speeds, S.VoiceSpeed); return i < 0 ? 0 : i; }
        set { S.VoiceSpeed = Speeds[Math.Clamp(value, 0, 2)]; main.Player.Rate = (float)S.VoiceSpeed; OnPropertyChanged(); main.Save(); }
    }

    // ---- распакованные архивы .7z ----

    /* 0 - внизу избранного новые, 1 - старые */
    public int FavoritesOrderIndex { get => S.FavoritesOldestLast ? 1 : 0; set { S.FavoritesOldestLast = value == 1; OnPropertyChanged(); main.Favorites.Reorder(); main.Save(); } }

    string savedCopies = "";
    public string SavedText => savedCopies;
    public bool AlwaysSaveCopy { get => S.AlwaysSaveCopy; set { S.AlwaysSaveCopy = value; OnPropertyChanged(); main.Save(); } }

    string? unpacked;
    public string UnpackedText => unpacked ?? "";
    public bool HasUnpacked => unpacked is not null;

    internal async void RefreshUnpacked()
    {
        var (all, saved) = await Task.Run(() =>
        {
            var unpacked = ArchiveCache.Default.Entries();
            return (unpacked.Where(e => !e.Keep).ToList(), unpacked.Where(e => e.Keep).Concat(ArchiveCache.Saved.Entries()).ToList());
        });
        savedCopies = saved.Count == 0 ? "пока нет" : $"{Plural.Of(saved.Count, "копия", "копии", "копий")}, {Plural.Size(saved.Sum(e => e.Bytes))} в папке программы";
        OnPropertyChanged(nameof(SavedText));
        unpacked = all.Count == 0 ? null : $"{Plural.Of(all.Count, "архив", "архива", "архивов")} .7z, {Plural.Size(all.Sum(e => e.Bytes))} в папке программы";
        OnPropertyChanged(nameof(UnpackedText));
        OnPropertyChanged(nameof(HasUnpacked));
    }

    [RelayCommand] Task ClearUnpacked() => main.ClearUnpackedAsync();

    public string SaveFolderText => S.SaveFolder ?? "как предложит система";

    [RelayCommand]
    async Task PickSaveFolder()
    {
        if (await main.Platform.PickFolderPathAsync("Папка для сохранений") is not { } path) return;
        if (path.Length == 0) { main.Error = "Эту папку нельзя выбрать для сохранений: у неё нет пути на устройстве. Выберите папку во внутренней памяти"; return; }
        S.SaveFolder = main.Platform.SaveFolder = path;
        OnPropertyChanged(nameof(SaveFolderText));
        main.Save();
    }

    /* «Забыть недавние и места в чатах»: список недавних и сохранённые места; открытые чаты остаются */
    [RelayCommand]
    void ClearHistory()
    {
        // Папки, свой вид и сохранённые копии остаются: забываются только чаты, которые открывались из чужих папок
        main.Change(l => { foreach (var c in l.Chats.Where(c => !c.IsSaved).ToList()) l.Remove(l.FindChat(c.Key)!.Node.Id); });
    }

    /* «Сбросить всё»: настройки по умолчанию; «кто я» в чатах и недавние не трогаются */
    [RelayCommand]
    void Reset()
    {
        var d = new AppSettings();
        (S.Theme, S.Zoom, S.TextScale, S.Time24, S.Wallpaper, S.OpenLast, S.ShowSpoilers) = (d.Theme, d.Zoom, d.TextScale, d.Time24, d.Wallpaper, d.OpenLast, d.ShowSpoilers);
        S.DateFormat = Dates.Mode = d.DateFormat;
        main.RefreshDates();
        main.RefreshSearch();
        (S.SearchFoldYo, S.SearchWordForms, S.SearchMatchCase, S.VoiceSpeed, S.SaveFolder, S.RememberRecent) = (d.SearchFoldYo, d.SearchWordForms, d.SearchMatchCase, d.VoiceSpeed, d.SaveFolder, d.RememberRecent);
        (S.ConfirmOpen, S.Autoplay, S.AlwaysSaveCopy, S.FavoritesOldestLast) = (d.ConfirmOpen, d.Autoplay, d.AlwaysSaveCopy, d.FavoritesOldestLast);
        main.Favorites.Reorder();
        main.Platform.SaveFolder = null;
        main.Player.Rate = 1;
        ThemeChanged?.Invoke(S.Theme);
        OnPropertyChanged(string.Empty);
        Display();
    }

    public string? Problem => main.Error;
}
