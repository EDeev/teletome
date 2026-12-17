using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Teletome.Core;

namespace Teletome.App.ViewModels;

/* Что рисовать в кружке чата или плашке папки: буквы и цвет по умолчанию или свой вид (Look) поверх них.
   Files - папка программы, где лежат свои картинки */
public sealed record Face(string Initials, int Color, Look? Look = null, bool IsFolder = false, bool IsExpanded = false, string? Files = null)
{
    public string? ImagePath => Look?.Image is { Length: > 0 } name && Files is not null ? Path.Combine(Files, "looks", Path.GetFileName(name)) : null;
}

/* Полоса открытой папки за строкой свёрнутого списка: цвет папки, начинается ли она этой строкой и кончается ли ею */
public sealed record FolderBand(int Color, bool Starts, bool Ends);

/* Строка списка: чат или папка. Отступ - Depth */
public sealed partial class SideRow : ObservableObject
{
    public required string Id { get; init; }
    public required Face Face { get; init; }
    public required string Name { get; init; }
    public string Preview { get; init; } = "";
    public string Date { get; init; } = "";
    public int Depth { get; init; }
    public bool IsFolder { get; init; }
    public bool IsChat => !IsFolder;
    public bool IsExpanded { get; init; }
    public bool IsPinned { get; init; }
    public bool IsSaved { get; init; }
    public bool IsOpen { get; init; }
    public bool InFolder { get; init; }

    /* Чат открыт, но в список не записан (демо или выключено «Помнить чаты»): двигать и менять его нельзя */
    public bool IsListed { get; init; } = true;
    public ChatEntry? Entry { get; init; }
    public string? Key { get; init; }
    public bool CanSave => IsListed && IsChat && !IsSaved;
    public string PinTitle => IsPinned ? "Открепить" : "Закрепить сверху";
    public bool CanPin => IsListed && IsChat && !InFolder;
    public string SavedTitle => Entry is { } e ? $"Копия в Teletome: {Plural.Size(e.SavedBytes)}" : "";

    /* Свёрнутый список: полосы папок, в которых лежит строка, и полное имя с папками для подсказки */
    public IReadOnlyList<FolderBand> Bands { get; set; } = [];
    public string FullName { get; set; } = "";
    public double MiniSize => Depth > 0 ? 38 : 46;
    [ObservableProperty] public partial bool IsSelected { get; set; }
    [ObservableProperty] public partial bool IsRenaming { get; set; }
    [ObservableProperty] public partial string NewName { get; set; } = "";
}

/* Папка в окне «Переместить»: отступ по вложенности */
public sealed record MoveTarget(string Id, string Name, Face Face, Avalonia.Thickness Indent);
public sealed record MoveQuestion(string Id, string Name, bool InFolder, IReadOnlyList<MoveTarget> Folders) { public bool HasFolders => Folders.Count > 0; }

/* Список чатов слева (на телефоне - стартовый экран): папки, избранное, поиск по названию, перетаскивание */
public sealed partial class SidebarViewModel(MainViewModel main) : ViewModelBase
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public ObservableCollection<SideRow> Rows { get; } = [];
    [ObservableProperty] public partial string Query { get; set; } = "";
    partial void OnQueryChanged(string value) => Rebuild();
    [ObservableProperty] public partial bool IsFavoritesOn { get; set; }
    [ObservableProperty] public partial MoveQuestion? Move { get; set; }
    public int FavoriteCount => Library.Favorites.Count;
    public bool IsEmpty => Rows.Count == 0 && Query.Length == 0;
    public bool NothingFound => Rows.Count == 0 && Query.Length > 0;
    public bool HasChats => !IsEmpty;

    Library Library => main.Library.Current;
    string? renaming;

    internal Face FaceOf(LibraryNode n) => n.Chat is { } c
        ? new Face(new Core.Model.Participant("r", c.Name).Initials, c.Color, n.Look, Files: main.Library.FilesPath)
        : new Face("", n.Look?.Color ?? 0, n.Look, true, n.Expanded, main.Library.FilesPath);

    internal void Rebuild()
    {
        var rows = new List<SideRow>();
        var open = main.OpenKeys;
        // открытые, но не записанные в список, - наверху
        if (Query.Length == 0)
            foreach (var vm in main.OpenUnlisted) rows.Add(new SideRow
            {
                Id = "open:" + vm.LibraryKey, Key = vm.LibraryKey, Name = vm.Chat.Name, Face = new Face(vm.Avatar.Initials, vm.Avatar.Color), IsOpen = true, IsListed = false,
                Preview = MainViewModel.PreviewOf(vm.Chat), Date = DateOf(vm.Chat.Last), IsSelected = !main.IsFavoritesOpen && vm == main.Current,
            });
        void Add(LibraryNode n, int depth, bool inFolder)
        {
            var row = new SideRow
            {
                Id = n.Id, Depth = depth, InFolder = inFolder, Face = FaceOf(n), IsFolder = n.IsFolder, Name = n.Chat?.Name ?? n.Folder!, Entry = n.Chat, Key = n.Chat?.Key,
                IsExpanded = n.Expanded, IsPinned = n.Pinned, IsSaved = n.Chat?.IsSaved == true, IsOpen = n.Chat is { } c && open.Contains(c.Key),
                Preview = n.Chat is { } e ? (e.Preview.Length > 0 ? e.Preview : e.Kind) : n.Children.Count == 0 ? "Пусто" : string.Join(", ", n.Children.Select(k => k.Chat?.Name ?? k.Folder)),
                Date = n.Chat is { } d ? DateOf(d.Last ?? d.Opened) : n.ChatCount.ToString("N0", Ru),
                IsSelected = !main.IsFavoritesOpen && n.Chat is { } s && main.Current?.LibraryKey == s.Key,
            };
            if (n.Id == renaming) (row.NewName, row.IsRenaming) = (n.Folder ?? "", true);
            rows.Add(row);
        }
        if (Query.Trim() is { Length: > 0 } q)
        {
            foreach (var (n, _, parent) in Library.All())
                if ((n.Chat?.Name ?? n.Folder!).Contains(q, StringComparison.CurrentCultureIgnoreCase)) Add(n, 0, parent is not null);
        }
        else
        {
            void Walk(List<LibraryNode> list, int depth) { foreach (var n in list) { Add(n, depth, depth > 0); if (n.IsFolder && n.Expanded) Walk(n.Children, depth + 1); } }
            Walk(Library.Nodes, 0);
        }
        Band(rows);
        // Меняем только то, что изменилось: иначе список дёргался бы при каждом действии, а поле переименования теряло фокус
        for (var i = 0; i < rows.Count; i++)
        {
            if (i < Rows.Count && Same(Rows[i], rows[i])) { Rows[i].IsSelected = rows[i].IsSelected; continue; }
            if (i < Rows.Count) Rows[i] = rows[i]; else Rows.Add(rows[i]);
        }
        while (Rows.Count > rows.Count) Rows.RemoveAt(Rows.Count - 1);
        IsFavoritesOn = main.IsFavoritesOpen;
        foreach (var p in new[] { nameof(FavoriteCount), nameof(IsEmpty), nameof(NothingFound), nameof(HasChats) }) OnPropertyChanged(p);
    }

    /* Полосы открытых папок: папка с видимым содержимым начинает свою, последняя строка содержимого её заканчивает */
    static void Band(List<SideRow> rows)
    {
        var path = new List<SideRow>();
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            path.RemoveRange(Math.Min(row.Depth, path.Count), path.Count - Math.Min(row.Depth, path.Count));
            row.FullName = string.Join(" / ", path.Select(p => p.Name).Append(row.Name));
            var next = i + 1 < rows.Count ? rows[i + 1].Depth : 0;
            var bands = path.Select((p, level) => new FolderBand(p.Face.Look?.Color ?? 0, false, next <= level)).ToList();
            if (row.IsFolder && next > row.Depth) bands.Add(new FolderBand(row.Face.Look?.Color ?? 0, true, false));
            row.Bands = bands;
            if (row.IsFolder) path.Add(row);
        }
    }

    static bool Same(SideRow a, SideRow b) => a.Id == b.Id && a.Face == b.Face && a.Name == b.Name && a.Preview == b.Preview && a.Date == b.Date && a.Depth == b.Depth
        && a.IsExpanded == b.IsExpanded && a.IsPinned == b.IsPinned && a.IsSaved == b.IsSaved && a.IsOpen == b.IsOpen && a.InFolder == b.InFolder
        && a.IsRenaming == b.IsRenaming && a.Entry == b.Entry && a.FullName == b.FullName && a.Bands.SequenceEqual(b.Bands);

    static string DateOf(DateTime? d) => d is { } x ? x.ToString(x.Year == DateTime.Now.Year ? "d MMM" : "d MMM yyyy", Ru) : "";

    // ---- действия ----

    [RelayCommand]
    async Task Open(SideRow? row)
    {
        if (row is null || row.IsRenaming) return;
        if (row.IsFolder) { main.Change(l => { if (l.Find(row.Id) is { } p) p.Node.Expanded = !p.Node.Expanded; }); return; }
        await main.OpenChatAsync(row.Key!);
    }

    [RelayCommand] void OpenFavorites() => main.IsFavoritesOpen = true;

    [RelayCommand] void NewFolder() => CreateFolder(null, null);
    [RelayCommand] void NewFolderInside(SideRow? row) { if (row is { IsFolder: true }) CreateFolder(row.Id, null); }

    /* Новая папка сразу просит имя; inside - в какой папке, take - какой узел в неё положить */
    void CreateFolder(string? inside, string? take)
    {
        Query = "";
        main.Change(l =>
        {
            var folder = l.AddFolder("Новая папка", l.All().Count(x => x.Node.IsFolder) % 6, inside);
            if (take is not null && l.Find(take) is { } t)
            {
                l.Move(folder.Id, take, DropPlace.Before);
                folder.Pinned = false;
                l.Move(take, folder.Id, DropPlace.Into);
            }
            renaming = folder.Id;
        });
    }

    [RelayCommand] void Rename(SideRow? row) { if (row is { IsFolder: true }) { renaming = row.Id; Rebuild(); } }

    internal void EndRename(SideRow row, bool save)
    {
        if (renaming != row.Id) return;
        renaming = null;
        var name = row.NewName.Trim();
        if (save && name.Length > 0 && name != row.Name) main.Change(l => { if (l.Find(row.Id) is { } p) p.Node.Folder = name.Length > 60 ? name[..60] : name; });
        else Rebuild();
    }

    [RelayCommand]
    void RemoveFolder(SideRow? row)
    {
        if (row is not { IsFolder: true }) return;
        // Отмена возвращает папку со всем, что в ней было и осталось в списке
        LibraryNode? folder = null;
        string[] inside = [];
        string? parent = null;
        var index = 0;
        main.Change(l => { if (l.Find(row.Id) is { } p) { (folder, parent, index) = (p.Node, p.Parent?.Id, p.Index); inside = p.Node.Children.Select(c => c.Id).ToArray(); } l.Unfold(row.Id); });
        if (folder is not { } f) return;
        main.ShowToast(inside.Length == 0 ? "Папка удалена" : "Папка удалена, чаты остались в списке", "Вернуть", () => main.Change(l =>
        {
            var back = new LibraryNode { Id = f.Id, Folder = f.Folder, Look = f.Look, Expanded = f.Expanded };
            var at = inside.Select(l.Find).FirstOrDefault(x => x is not null);
            if (at is { } place) place.List.Insert(place.Index, back);
            else
            {
                // Пустая папка встаёт туда, где была; папки над ней уже может не быть
                var list = parent is null ? l.Nodes : l.Find(parent)?.Node.Children ?? l.Nodes;
                list.Insert(Math.Min(index, list.Count), back);
            }
            foreach (var id in inside) l.Move(id, back.Id, DropPlace.Into);
            back.Expanded = f.Expanded;
        }));
    }

    [RelayCommand] void Pin(SideRow? row) { if (row is not null) main.Change(l => l.Pin(row.Id, !row.IsPinned)); }

    [RelayCommand]
    void AskMove(SideRow? row)
    {
        if (row is not { IsListed: true } || Library.Find(row.Id) is not { } from) return;
        var folders = Library.All().Where(x => x.Node.IsFolder && !from.Node.Contains(x.Node.Id) && x.Node != from.Parent)
            .Select(x => new MoveTarget(x.Node.Id, x.Node.Folder!, FaceOf(x.Node), new Avalonia.Thickness(x.Depth * 20, 0, 0, 0))).ToList();
        Move = new MoveQuestion(row.Id, row.Name, from.Parent is not null, folders);
    }

    [RelayCommand] void CancelMove() => Move = null;
    [RelayCommand] void MoveTo(MoveTarget? t) { if (Move is { } m && t is not null) { Move = null; Drop(m.Id, t.Id, DropPlace.Into); } }
    [RelayCommand] void MoveOut() { if (Move is { } m) { Move = null; Drop(m.Id, null, DropPlace.Into); } }
    [RelayCommand] void MoveToNew() { if (Move is { } m) { Move = null; CreateFolder(null, m.Id); } }

    /* Перетащили строку к другой (или на свободное место - target null) */
    internal void Drop(string id, string? target, DropPlace place)
    {
        var ok = true;
        main.Change(l => ok = l.Move(id, target, place));
        if (!ok && target is not null && id != target) main.ShowToast(Library.Find(id)?.Node.Contains(target) == true ? "Папку нельзя положить внутрь неё самой" : "Слишком глубоко: папки вкладываются до 20 уровней");
    }

    internal bool CanDrop(string id, string target) => id != target && Library.Find(id) is { } p && !p.Node.Contains(target);
}
