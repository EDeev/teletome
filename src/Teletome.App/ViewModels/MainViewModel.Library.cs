using System.Text.RegularExpressions;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Teletome.App.Services;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.ViewModels;

/* Сообщение внизу с необязательной кнопкой: «Вернуть», «Открыть» */
public sealed record Toast(string Text, string? ActionTitle, Action? Run) { public bool HasAction => Run is not null; }

/* Оболочка, часть про список чатов: библиотека, избранное, копии чатов, свой вид */
public sealed partial class MainViewModel
{
    public LibraryStore Library { get; }
    public SidebarViewModel Sidebar { get; }
    public FavoritesViewModel Favorites { get; }

    /* Открытое «Избранное» занимает место ленты */
    [ObservableProperty] public partial bool IsFavoritesOpen { get; set; }
    [ObservableProperty] public partial LookViewModel? Look { get; set; }
    [ObservableProperty] public partial Toast? Toast { get; set; }

    partial void OnIsFavoritesOpenChanged(bool value)
    {
        if (value) { Favorites.Rebuild(); Current?.AutoPlay(null); Player.Stop(); }
        Sidebar.Rebuild();
    }

    /* Список чатов при первом запуске 1.1: прежние недавние */
    Library FromRecent()
    {
        var l = new Library();
        foreach (var r in Settings.Recent.AsEnumerable().Reverse())
            if (r is { Paths.Count: > 0, Name: not null })
                l.AddChat(new ChatEntry
                {
                    // Вид чата в недавних записан словами; по ним восстанавливается семейство для ключа
                    Key = r.ChatId is { } id ? $"{FamilyOf(r.Kind ?? "")}:{id}" : $"name:{r.Name}",
                    Paths = r.Paths, Name = r.Name, Kind = r.Kind ?? "", Color = (int)((r.ChatId ?? r.Name.Length) % 7), Opened = r.Opened, AnchorMessageId = r.AnchorMessageId,
                });
        return l;
    }

    static string FamilyOf(string kind) => kind.ToLowerInvariant() switch
    {
        var k when k.Contains("канал") => "channel",
        var k when k.Contains("групп") => "group",
        var k when k.Contains("бот") => "bot",
        "избранное" => "saved",
        "личный чат" => "personal",
        _ => "unknown",
    };

    /* Изменить список чатов или избранное: сохранить и показать. false - на диск не записалось */
    internal bool Change(Action<Library> change, Action<Library>? after = null)
    {
        var saved = false;
        try { saved = Library.Update(change, after); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Список чатов не сохранился: " + e.Message; }
        LibraryChanged();
        return saved;
    }

    void LibraryChanged()
    {
        if (Library.TakeProblem() is { } problem) Error = problem;
        Sidebar.Rebuild();
        if (IsFavoritesOpen) Favorites.Rebuild();
        foreach (var vm in open) MarkFavorites(vm);
        foreach (var vm in open) ShowLook(vm);
    }

    /* Окно снова на переднем плане: другое окно Teletome могло изменить список */
    public void RefreshLibrary() { if (Library.Refresh()) LibraryChanged(); }

    internal HashSet<string> OpenKeys => open.Select(o => o.LibraryKey).ToHashSet();
    internal IEnumerable<ChatViewModel> OpenUnlisted => open.Where(o => Library.Current.FindChat(o.LibraryKey) is null);

    /* Кружок в шапке и отметка «сохранён» - из списка чатов. Не записанный в список чат (демо) сохранять некуда */
    void ShowLook(ChatViewModel vm)
    {
        vm.Face = FaceOf(vm);
        vm.IsSaved = Library.Current.FindChat(vm.LibraryKey)?.Node.Chat is not { IsSaved: false };
    }

    Face FaceOf(ChatViewModel vm) => Library.Current.FindChat(vm.LibraryKey)?.Node is { } n ? Sidebar.FaceOf(n) : new Face(vm.Avatar.Initials, vm.Avatar.Color);

    internal static string PreviewOf(Chat chat)
    {
        if (chat.Messages.LastOrDefault() is not { } last) return "";
        var text = (last.Author is { } a && chat.IsGroup ? a.Name.Split(' ')[0] + ": " : "") + Regex.Replace(last.SafePreview.Trim(), @"\s+", " ");
        return text.Length > 160 ? text[..160] : text;
    }

    void Remember(ChatViewModel vm, IReadOnlyList<string> paths)
    {
        vm.ListedPaths = paths;
        if (!Settings.RememberRecent) return;   // настройка «Помнить чаты» выключена
        var key = vm.LibraryKey;
        ChatEntry? copy = null;
        Change(l =>
        {
            var had = l.FindChat(key)?.Node.Chat;
            // Ключ из прежних недавних собран по словам и мог не угадать вид: узнаём чат по номеру и пути
            if (had is null && l.Find(n => n.Chat is { } c && c.Paths.SequenceEqual(paths)) is { } same) had = same.Node.Chat;
            // Открыли другую выгрузку чата, у которого есть сохранённая копия: в списке остаётся копия, иначе она потерялась бы
            // на диске. Выгрузку с копией можно склеить - тогда среди путей есть и она
            if (had is { IsSaved: true } && !had.Paths.All(paths.Contains))
            {
                copy = had;
                if (l.Find(n => n.Chat == had) is { } at) at.Node.Chat = had with { Key = key, Opened = DateTime.Now };
                return;
            }
            var entry = new ChatEntry
            {
                Key = key, Paths = paths, Name = vm.Chat.Name, Kind = vm.Chat.KindTitle, Color = vm.Avatar.Color, Opened = DateTime.Now, Preview = PreviewOf(vm.Chat), Last = vm.Chat.Last,
                AnchorMessageId = had?.AnchorMessageId,
                // Открыли ту же копию - она и остаётся сохранённой; другие пути (добавили выгрузку) - это уже не копия
                Origin = had is { IsSaved: true } && had.Paths.SequenceEqual(paths) ? had.Origin : null, SavedBytes = had is { IsSaved: true } && had.Paths.SequenceEqual(paths) ? had.SavedBytes : 0,
            };
            if (had is not null && l.Find(n => n.Chat == had) is { } place) place.Node.Chat = entry; else l.AddChat(entry);
        });
        // Тот же исходник, что и у копии, - сказать нечего, если только в нём не появилось новое
        if (copy is { } c && !(c.Origin!.SequenceEqual(paths) && c.Last == vm.Chat.Last && c.Preview == PreviewOf(vm.Chat)))
            ShowToast("В списке осталась сохранённая копия этого чата", "Склеить с ней", () => { if (open.Contains(vm)) _ = MergeInto(vm, [.. c.Paths, .. paths.Except(c.Paths)]); });
    }

    /* Место, где остановились: при следующем открытии вернёмся туда */
    public void SaveAnchor(ChatViewModel vm)
    {
        if (vm.Chat.Messages.Count == 0 || Library.Current.FindChat(vm.LibraryKey) is null) return;
        var at = vm.Chat.Messages[Math.Clamp(vm.VisibleMessageIndex, 0, vm.Chat.Messages.Count - 1)].Id;
        try { Library.Update(l => { if (l.FindChat(vm.LibraryKey)?.Node is { Chat: { } c } n) n.Chat = c with { AnchorMessageId = at }; }); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Список чатов не сохранился: " + e.Message; }
    }

    /* Открыть чат из списка: уже открытый показать, остальные прочитать */
    public async Task<ChatViewModel?> OpenChatAsync(string key)
    {
        IsFavoritesOpen = false;
        var c = Library.Current.FindChat(key)?.Node.Chat;
        // Тот же чат может быть открыт из другой выгрузки - строка списка ведёт к своей
        if (open.FirstOrDefault(o => o.LibraryKey == key && (c is null || o.ListedPaths.SequenceEqual(c.Paths))) is { } ready) { Current = ready; return ready; }
        if (c is null) return null;
        return await OpenPathsAsync(c.Paths, c.AnchorMessageId);
    }

    /* Последний открывавшийся чат - для «Открывать последний чат при запуске» */
    public ChatEntry? LastChat => Library.Current.Chats.MaxBy(c => c.Opened);

    // ---- избранное ----

    void MarkFavorites(ChatViewModel vm) => vm.ShowFavorites(Library.Current.Favorites.Where(f => f.ChatKey == vm.LibraryKey).Select(f => f.MessageId).ToHashSet());

    internal async Task ToggleFavoriteAsync(ChatViewModel vm, Message m)
    {
        if (Library.Current.FavoriteOf(vm.LibraryKey, m.Id) is { } had) { RemoveFavorite(had); return; }
        await AddFavoritesAsync(vm, [m]);
        ShowToast("Добавлено в избранное", "Открыть", () => IsFavoritesOpen = true);
    }

    /* Вложение копируется в фоне: видео в десятки мегабайт не должно останавливать окно */
    internal async Task AddFavoritesAsync(ChatViewModel vm, IReadOnlyList<Message> messages)
    {
        var look = Library.Current.FindChat(vm.LibraryKey)?.Node.Look;
        var files = Library.FilesPath;
        List<Favorite> made;
        try { made = await Task.Run(() => messages.Select(m => FavoriteFiles.Create(vm.Chat, m, files, look)).ToList()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ObjectDisposedException) { Error = "Не удалось добавить в избранное: " + e.Message; return; }
        Change(l => { foreach (var f in made) if (l.FavoriteOf(f.ChatKey, f.MessageId) is null) l.Favorites.Add(f); });
    }

    internal void RemoveFavorite(Favorite f)
    {
        Change(l => l.Favorites.RemoveAll(x => x.ChatKey == f.ChatKey && x.MessageId == f.MessageId));
        ShowToast("Убрано из избранного", "Вернуть", () => Change(l => { if (l.FavoriteOf(f.ChatKey, f.MessageId) is null) l.Favorites.Add(f); }));
    }

    internal async Task ShowFavoriteAsync(Favorite f)
    {
        if (!OpenKeys.Contains(f.ChatKey) && Library.Current.FindChat(f.ChatKey) is null) { ShowToast("Этого чата больше нет в списке, но сообщение сохранилось"); return; }
        if (open.FirstOrDefault(o => o.LibraryKey == f.ChatKey && o.Chat.FindById(f.MessageId) is not null) is { } ready) { IsFavoritesOpen = false; Current = ready; }
        else ready = await OpenChatAsync(f.ChatKey);
        if (ready is not { } vm) return;
        if (vm.Chat.FindById(f.MessageId) is { } m) { vm.IsStatsOpen = false; PhoneTab = 0; vm.GoToMessage(m.Index); }
        else ShowToast("В этой выгрузке такого сообщения нет");
    }

    // ---- сообщение внизу ----

    DispatcherTimer? toastTimer;

    internal void ShowToast(string text, string? action = null, Action? run = null)
    {
        Toast = new Toast(text, action, run);
        toastTimer?.Stop();
        toastTimer = new DispatcherTimer(TimeSpan.FromSeconds(6), DispatcherPriority.Background, (_, _) => { toastTimer?.Stop(); Toast = null; });
        toastTimer.Start();
    }

    [RelayCommand] void RunToast() { var t = Toast; Toast = null; t?.Run?.Invoke(); }

    // ---- свой вид ----

    [RelayCommand] void ChangeLook(SideRow? row) { if (row is { IsListed: true } && Library.Current.Find(row.Id) is { } p) Look = new LookViewModel(this, p.Node); }

    // ---- закрыть и убрать ----

    [RelayCommand]
    void CloseChat(SideRow? row)
    {
        if ((row is null || Current?.LibraryKey == row.Key ? Current : open.FirstOrDefault(o => o.LibraryKey == row.Key)) is { } vm) CloseChat(vm);
    }

    void CloseChat(ChatViewModel vm)
    {
        SaveAnchor(vm);
        open.Remove(vm);
        vm.Dispose();
        if (Current == vm) Current = open.LastOrDefault();
        Sidebar.Rebuild();
    }

    const string OnlyCopy = "Самого архива на прежнем месте не видно: возможно, эта копия единственная. Удалённое не вернуть.";

    /* «Убрать из списка»: чат закрывается и пропадает. Если он открывался из распакованного .7z или из сохранённой копии,
       сначала спрашиваем о ней. Исходные папка и архив не трогаются никогда */
    [RelayCommand]
    async Task RemoveChat(SideRow? row)
    {
        if (row is not { IsChat: true }) return;
        var vm = open.FirstOrDefault(o => o.LibraryKey == row.Key);
        var entry = Library.Current.FindChat(row.Key!)?.Node.Chat;
        var paths = entry?.Paths ?? vm?.Chat.Sources.Select(s => s.Location).ToList() ?? [];
        var needed = Library.Current.Chats.Where(c => c.Key != row.Key).SelectMany(c => c.Paths)
            .Concat(open.Where(o => o.LibraryKey != row.Key).SelectMany(o => o.Chat.Sources.Select(s => s.Location))).ToList();
        // Всё, что ходит на диск, - в фоне: архив мог лежать в сетевой папке, которая сейчас не отвечает
        var (spare, originals) = await Task.Run(() =>
        {
            var used = needed.SelectMany(CopiesFor).Select(e => e.Directory).ToHashSet();
            var list = paths.SelectMany(CopiesFor).DistinctBy(e => e.Directory).Where(e => !used.Contains(e.Directory)).ToList();
            return (list, list.All(ArchiveCache.HasOriginal));
        });
        string? answer = null;
        if (spare.Count > 0)
        {
            var size = Plural.Size(spare.Sum(e => e.Bytes));
            answer = await AskUnpackedAsync(spare.Any(e => e.Keep)
                ? new UnpackedQuestion("Убрать чат из списка?", $"Вместе с чатом «{row.Name}» удалится его копия в Teletome, {size}. Избранное из него останется.",
                    originals ? "Исходная выгрузка останется на месте, чат можно будет открыть из неё снова." : "Исходной выгрузки на прежнем месте не видно: возможно, эта копия единственная. Удалённое не вернуть.", "Убрать и удалить", null)
                : new UnpackedQuestion("Убрать чат из списка?", $"«{row.Name}» открыт из архива .7z. Распакованная копия занимает {size} в папке программы.",
                    originals ? "Сам архив останется на месте. Если удалить копию, при следующем открытии он распакуется заново." : OnlyCopy, "Удалить копию", "Оставить копию"));
            if (answer is null) return;
        }
        foreach (var o in open.Where(o => o.LibraryKey == row.Key).ToList()) CloseChat(o);
        if (!await ChangeWithCopiesAsync(row.Key!, entry, answer == "delete" ? spare : [], [], (l, p) => l.Remove(p.Node.Id))) return;
        if (Library.Current.Favorites.Any(f => f.ChatKey == row.Key)) ShowToast("Чат убран. Избранное из него осталось", "Открыть", () => IsFavoritesOpen = true);
    }

    /* Копии, из которых открывается этот путь: распакованный архив или сохранённая копия чата */
    static IEnumerable<UnpackedArchive> CopiesFor(string path) => ArchiveCache.Default.EntriesFor(path).Concat(ArchiveCache.Saved.Owner(path) is { } s ? [s] : []);

    /* Чат открывается из файлов этой копии */
    static bool Uses(ChatEntry c, UnpackedArchive e) => c.Paths.Any(p => p == e.Directory || p.StartsWith(e.Directory + Path.DirectorySeparatorChar, StringComparison.Ordinal));

    /* Изменить или убрать чат вместе с его копиями. Всё решается под замком списка: другое окно могло за время вопроса
       добавить выгрузку или сохранить копию. Копия занята или список не записался - не меняется ничего, причина в Error.
       copies удаляются, release снова становятся временными */
    async Task<bool> ChangeWithCopiesAsync(string key, ChatEntry? expected, IReadOnlyList<UnpackedArchive> copies, IReadOnlyList<UnpackedArchive> release, Action<Library, Library.Place> change)
    {
        ArchiveCache.Removal? taken = null;
        string? why = null;
        Action? undo = null;
        var saved = Change(l =>
        {
            var place = l.FindChat(key);
            if (place is null && expected is null) { if (copies.Count == 0) return; }
            else if (place?.Node.Chat is not { } now || expected is null || !now.Paths.SequenceEqual(expected.Paths)) { why = "Этот чат тем временем изменили в другом окне Teletome. Попробуйте ещё раз"; return; }
            try { taken = ArchiveCache.Removal.Begin(copies.Where(e => !l.Chats.Any(c => c.Key != key && (Uses(c, e) || c.Paths.Any(e.IsFrom))))); }
            catch (Exception e) when (e is ExportException or IOException or UnauthorizedAccessException) { why = e is ExportException ? e.Message : "Копия не удалена: " + e.Message; return; }
            if (place is null) return;
            var was = place.Node.Chat;
            change(l, place);
            undo = () => { place.Node.Chat = was; if (!place.List.Contains(place.Node)) place.List.Insert(Math.Min(place.Index, place.List.Count), place.Node); };
        }, l => { if (undo is not null) Release(l, release); });
        if (why is null && !saved && copies.Count + release.Count > 0)
        {
            // В файле чат по-прежнему открывается из этих копий - возвращаем их
            taken?.Undo();
            undo?.Invoke();
            LibraryChanged();
            why = Error ?? "Список чатов сейчас не сохраняется, поэтому копия не удалена";
        }
        if (why is not null) { Error = why; return false; }
        if (taken is { } t)
            try { await Task.Run(t.Finish); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Файлы копии удалились не полностью: " + e.Message; }
        SettingsPage.RefreshUnpacked();
        return true;
    }

    /* Снова считать копии временными - кроме тех, из которых открывается чат в списке. Только из after у Change: под замком,
       по свежему списку и после записи. Не вышло - копия останется сохранённой, это безопаснее */
    static void Release(Library l, IReadOnlyList<UnpackedArchive> copies)
    {
        foreach (var x in copies.Where(x => !l.Chats.Any(c => Uses(c, x))))
            try { CacheOf(x).SetKeep(x, false); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static ArchiveCache CacheOf(UnpackedArchive e) => Path.GetDirectoryName(e.Directory) == ArchiveCache.Saved.Root ? ArchiveCache.Saved : ArchiveCache.Default;

    async Task DeleteTemporaryAsync(IReadOnlyList<UnpackedArchive> entries)
    {
        try { await Task.Run(() => { foreach (var e in entries) CacheOf(e).Remove(e, temporaryOnly: true); }); }
        catch (ExportException e) { Error = e.Message; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Файлы копии удалились не полностью: " + e.Message; }
        SettingsPage.RefreshUnpacked();
    }

    /* Настройки, «Распакованные архивы»: удалить все, кроме открытых сейчас и сохранённых по просьбе */
    internal async Task ClearUnpackedAsync()
    {
        var cache = ArchiveCache.Default;
        var inUse = open.SelectMany(o => o.Chat.Sources).Select(s => s.Location).ToList();
        var (spare, alone) = await Task.Run(() =>
        {
            var used = inUse.SelectMany(cache.EntriesFor).Select(e => e.Directory).ToHashSet();
            var list = cache.Entries().Where(e => !e.Keep && !used.Contains(e.Directory)).ToList();
            return (list, list.Count(e => !ArchiveCache.HasOriginal(e)));
        });
        if (spare.Count == 0) { Error = "Все распакованные архивы сейчас открыты. Закройте чат, чтобы удалить его копию"; return; }
        var answer = await AskUnpackedAsync(new UnpackedQuestion("Удалить распакованные архивы?",
            $"Освободится {Plural.Size(spare.Sum(e => e.Bytes))}. Открытые сейчас и сохранённые чаты не тронем.",
            alone > 0
                ? $"У {alone} из {spare.Count} архива на прежнем месте не видно: возможно, эти копии единственные. Удалённое не вернуть."
                : "Архивы .7z останутся на месте и при следующем открытии распакуются заново.", "Удалить", null));
        if (answer != "delete") return;
        await DeleteTemporaryAsync(spare);
        RefreshLibrary();
        var listed = Library.Current.Chats.SelectMany(c => c.Paths).Distinct().ToList();
        var gone = await Task.Run(() => listed.Where(p => (ArchiveCache.IsArchive(p) || spare.Any(e => p.StartsWith(e.Directory, StringComparison.Ordinal))) && !ChatLoader.CanOpen(p)).ToHashSet());
        if (gone.Count > 0) Change(l => { foreach (var c in l.Chats.Where(c => c.Paths.Any(gone.Contains)).ToList()) l.Remove(l.FindChat(c.Key)!.Node.Id); });
    }

    // ---- копия чата в приложении ----

    /* Из строки списка сохраняется то, что в списке; из меню открытого чата - он сам */
    [RelayCommand] Task SaveCopy(SideRow? row) => row is null ? SaveCopyAsync(Current?.LibraryKey, Current) : SaveCopyAsync(row.Key, null);

    /* Откуда взята выгрузка: у копии это исходный путь из её описания, у остальных - сам путь */
    static string OriginOf(string path) => ArchiveCache.Saved.Owner(path) is { Sources: [var first, ..] } ? first.Path : path;

    internal async Task SaveCopyAsync(string? key, ChatViewModel? vm)
    {
        if (key is null || loading is not null || Library.Current.FindChat(key)?.Node.Chat is not { IsSaved: false } entry) return;
        // Один чат может быть открыт из двух разных выгрузок: берём ту, что стоит в списке
        vm ??= open.FirstOrDefault(o => o.LibraryKey == key && o.ListedPaths.SequenceEqual(entry.Paths));
        var paths = vm?.ListedPaths ?? entry.Paths;
        using var cts = new CancellationTokenSource();
        loading = cts;
        (LoadTitle, LoadText, LoadHint, LoadProgress, CanCancelLoad, IsLoading, Error) = (entry.Name, "Сохраняю копию…", "После этого исходную папку можно перенести или удалить", -1, true, true, null);
        var all = new List<UnpackedArchive>();      // по порядку выгрузок
        var made = new List<UnpackedArchive>();     // скопированы сейчас
        var kept = new List<UnpackedArchive>();     // лежали распакованными, теперь сохранены
        try
        {
            var progress = new UiProgress(p =>
            {
                if (cts.IsCancellationRequested || loading != cts) return;
                LoadProgress = p.Fraction;
                LoadText = p.ByFiles ? $"Сохраняю копию: {p.Done} из {p.Total} файлов" : $"Сохраняю копию: {Plural.Size(p.Done)} из {Plural.Size(p.Total)}";
            });
            var origin = await Task.Run(() =>
            {
                // Открытый чат копируется из того, из чего открыт: папку, выбранную через систему телефона, по пути уже не открыть
                var sources = new List<IExportStorage>();
                try
                {
                    if (vm is not null) sources.AddRange(vm.Chat.Sources.Select(s => s.Storage));
                    else foreach (var p in paths) sources.Add(ChatLoader.OpenStorage(p, progress, cts.Token));
                    foreach (var s in sources)
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        if (s is not UnpackedStorage { Archive: var a }) { made.Add(ArchiveCache.Saved.Save(s, progress, cts.Token)); all.Add(made[^1]); continue; }
                        // Уже лежит у нас: распакованный .7z или копия, к которой добавили ещё одну выгрузку. Отметку читаем свежую
                        var had = CacheOf(a).Owner(a.Directory)?.Keep == true;
                        all.Add(CacheOf(a).SetKeep(a, true));
                        if (!had) kept.Add(a);
                    }
                }
                finally { if (vm is null) foreach (var s in sources) s.Dispose(); }
                return paths.Select(OriginOf).ToList();
            }, cts.Token);
            CanCancelLoad = false;
            var folders = all.Select(e => e.Folder).ToList();
            var why = "пока она делалась, этот чат изменили в другом окне Teletome. Попробуйте ещё раз";
            Action? undo = null;
            var saved = Change(l =>
            {
                // Пока копировали, другое окно могло добавить выгрузку или убрать чат - чужую правку не затираем
                if (l.FindChat(key)?.Node is not { Chat: { IsSaved: false } c } n || !c.Paths.SequenceEqual(entry.Paths)) return;
                // Отметку ставим ещё раз, уже под замком списка: другое окно могло снять её, отменяя своё сохранение
                try { foreach (var e in all) CacheOf(e).SetKeep(e, true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { why = e.Message; return; }
                n.Chat = c with { Origin = origin, Paths = folders, SavedBytes = all.Sum(e => e.Bytes) };
                undo = () => n.Chat = c;
            });
            if (undo is null || !saved)
            {
                if (undo is not null) { undo(); LibraryChanged(); why = "список чатов сейчас не записывается"; }
                throw new ExportException("Копия чата не сохранилась: " + why);
            }
            loading = null;
            // Открытый чат переоткрывается уже из копии: исходную папку могут удалить сразу же
            if (vm is not null && open.Contains(vm)) { if (made.Count > 0) await MergeInto(vm, folders); else vm.ListedPaths = folders; }
            ShowToast("Копия сохранена. Чат теперь открывается из неё");
        }
        catch (Exception e) when (e is OperationCanceledException or ExportException or IOException or UnauthorizedAccessException)
        {
            // Снимаем только свои отметки и только там, где копию не успело сохранить другое окно
            if (kept.Count > 0) Change(_ => { }, l => Release(l, kept));
            if (e is not OperationCanceledException) Error = e is ExportException ? e.Message : "Копия чата не сохранилась: " + e.Message;
            await Task.Run(() =>
            {
                foreach (var x in made) try { ArchiveCache.Saved.Remove(x); } catch (Exception y) when (y is ExportException or IOException or UnauthorizedAccessException) { }
            });
        }
        finally
        {
            if (loading == cts) loading = null;
            if (loading is null) IsLoading = false;
        }
        SettingsPage.RefreshUnpacked();
    }

    /* «Копия в Teletome»: удалить копию и снова открывать чат из исходной выгрузки */
    [RelayCommand]
    async Task DropCopy(SideRow? row)
    {
        if (row?.Key is not { } key || Library.Current.FindChat(key)?.Node.Chat is not { IsSaved: true } entry) return;
        // Сверяем сами исходники: .7z «открывается» и без файла, пока цела его распакованная копия
        var (copies, back) = await Task.Run(() =>
        {
            var list = entry.Paths.SelectMany(CopiesFor).DistinctBy(e => e.Directory).ToList();
            return (list, entry.Origin!.All(ChatLoader.CanOpen) && list.All(ArchiveCache.HasOriginal));
        });
        if (await AskUnpackedAsync(new UnpackedQuestion("Копия хранится в Teletome", $"«{entry.Name}» открывается из копии и не зависит от папки, откуда его взяли. Копия занимает {Plural.Size(entry.SavedBytes)}.",
                back ? "Если удалить копию, чат снова будет открываться из исходной выгрузки." : "Исходной выгрузки на прежнем месте не видно: возможно, эта копия единственная. Если удалить её, чат пропадёт из списка.",
                "Удалить копию", "Оставить копию")) != "delete") return;
        var mine = open.Where(o => o.LibraryKey == key && o.ListedPaths.SequenceEqual(entry.Paths)).ToList();
        var wasCurrent = mine.Contains(Current!);
        foreach (var o in mine) CloseChat(o);
        // Распакованный .7z остаётся временной копией, как обычно; настоящая копия удаляется
        var temp = copies.Where(c => back && CacheOf(c) == ArchiveCache.Default).ToList();
        if (!await ChangeWithCopiesAsync(key, entry, copies.Except(temp).ToList(), temp, (l, p) =>
        {
            if (back) p.Node.Chat = p.Node.Chat! with { Paths = entry.Origin!, Origin = null, SavedBytes = 0 }; else l.Remove(p.Node.Id);
        })) return;
        if (back && wasCurrent) await OpenChatAsync(key);
    }

    /* Уборка при запуске: вложения и картинки, на которые больше ничто не ссылается */
    internal void Tidy()
    {
        if (Library.Problem is not null) return;    // список не прочитался - неизвестно, что ещё нужно
        var (lib, files) = (Library.Current, Library.FilesPath);
        _ = Task.Run(() => FavoriteFiles.Sweep(lib, files));
    }
}
