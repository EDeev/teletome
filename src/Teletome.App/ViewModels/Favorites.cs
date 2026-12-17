using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Teletome.App.Services;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.ViewModels;

/* Карточка избранного: откуда сообщение, текст с оформлением, картинка или файл. Чата может уже не быть */
public sealed partial class FavoriteCard : ObservableObject, Controls.ILazyLoad
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    public required Favorite Item { get; init; }
    public required Face Face { get; init; }
    public required bool IsGone { get; init; }
    public string ChatName => Item.ChatName;
    public string Author => Item.Author;
    public bool ShowAuthor => Item.Author != Item.ChatName;
    public int AuthorColor => Item.AuthorColor;
    public string When => Dates.Day(Item.Date) + Item.Date.ToString(", HH:mm", Ru);
    public IReadOnlyList<TextSpan> Spans => Item.Text;
    public bool HasText => Item.Text.Count > 0 && Item.Plain.Length > 0;

    /* Картинка: само фото, стикер или миниатюра видео */
    public required string? PicturePath { get; init; }
    public required string? FilePath { get; init; }
    public bool HasPicture => PicturePath is not null;
    public FavoriteMedia? Media => Item.Media;
    public bool HasFile => Media is { Poll: null } && !(HasPicture && Media.Kind is MessageKind.Photo or MessageKind.Sticker);
    public PollVm? Poll => Media?.Poll is { Answers: not null } p ? new PollVm { Source = null, Poll = p } : null;
    public bool IsPlace => Media?.Link is not null;
    public string FileTitle => Media?.Title ?? "";
    public string FileInfo => Media is not { } m ? "" : string.Join(" · ", new[] { m.Note, m.Size is { } s ? Plural.Size(s) : null, FilePath is null ? m.Missing : null }.Where(x => x is not null));
    public bool CanOpenFile => FilePath is not null;
    [ObservableProperty] public partial Bitmap? Picture { get; set; }

    /* Медиа под спойлером и в избранном размыто, пока на него не нажали */
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsBlurred))] public partial bool Revealed { get; set; }
    public bool IsBlurred => Media?.Spoiler == true && !Revealed;

    int load;
    public async void EnsureLoaded()
    {
        if (load != 0 || PicturePath is null) return;
        var mine = load = ++Controls.Lazy.Counter;
        var b = await Task.Run(() =>
        {
            try { using var s = File.OpenRead(PicturePath); return Bitmap.DecodeToWidth(s, 900, BitmapInterpolationMode.MediumQuality); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
        });
        if (load == mine) Picture = b;
    }
    public void Release() { load = 0; Picture = null; }
}

public sealed record FavoriteChip(string? Key, string Title, bool IsOn);

/* Экран «Избранное»: сообщения из всех чатов, добавленное последним внизу, как в чате (настройка переворачивает); отбор по чату
   и поиск */
public sealed partial class FavoritesViewModel(MainViewModel main) : ViewModelBase
{
    public IReadOnlyList<FavoriteCard> Cards { get; private set; } = [];

    /* На экране - низ списка: сотни карточек с оформленным текстом рисовались бы секунды. Верх добавляется порциями, когда до
       него долистали (More); hidden - сколько карточек сверху ещё не показано */
    public ObservableCollection<FavoriteCard> Shown { get; } = [];
    const int Portion = 40;
    int hidden;
    public bool HasMore => hidden > 0;
    internal void More() { hidden = Math.Max(0, hidden - Portion); Show(); }

    /* Экран выполняет изменение списка сам, чтобы видимые карточки не сдвинулись */
    internal Action<Action>? Around { get; set; }

    /* Меняем только то, что изменилось: полная пересборка сбивала бы место, докуда долистали, и закрывала бы открытые спойлеры */
    void Show()
    {
        hidden = Math.Min(hidden, Cards.Count);
        var want = Cards.Skip(hidden).ToList();
        if (want.SequenceEqual(Shown)) return;
        if (Around is { } around) around(() => Apply(want)); else Apply(want);
    }

    void Apply(List<FavoriteCard> want)
    {
        var keep = want.ToHashSet();
        for (var i = Shown.Count - 1; i >= 0; i--) if (!keep.Contains(Shown[i])) Shown.RemoveAt(i);
        var here = Shown.ToHashSet();
        for (var i = 0; i < want.Count; i++)
        {
            if (i < Shown.Count && Shown[i] == want[i]) continue;
            if (here.Contains(want[i])) Shown.Move(Shown.IndexOf(want[i]), i); else Shown.Insert(i, want[i]);
        }
    }
    [ObservableProperty] public partial string Query { get; set; } = "";
    [ObservableProperty] public partial string? ChatKey { get; set; }
    partial void OnQueryChanged(string value) => Reorder();
    partial void OnChatKeyChanged(string? value) => Reorder();

    /* Список стал другим (открыли, отобрали, перевернули) - показать его низ */
    public event Action? ShowEnd;
    internal void Reorder() { Rebuild(fromEnd: true); ShowEnd?.Invoke(); }

    IReadOnlyList<Favorite> All => main.Library.Current.Favorites;
    public string Subtitle => Plural.Messages(All.Count) + (Views.Device.IsTouch ? "" : " · хранятся отдельно от выгрузок");
    public bool IsEmpty => All.Count == 0;
    public bool NothingFound => All.Count > 0 && Cards.Count == 0;
    public bool HasChips => Chips.Count > 2;
    public string EmptyHint => Views.Device.IsTouch ? "Нажмите и подержите сообщение, затем \"Ещё\" и \"В избранное\"" : "Добавляйте сообщения правой кнопкой или Ctrl+D";

    /* «Все чаты» и по чипу на чат, из которого есть избранное */
    public IReadOnlyList<FavoriteChip> Chips => [new(null, "Все чаты", ChatKey is null), .. All.DistinctBy(f => f.ChatKey).Select(f => new FavoriteChip(f.ChatKey, f.ChatName, f.ChatKey == ChatKey))];

    /* fromEnd - список стал другим, показать только его низ */
    internal void Rebuild(bool fromEnd = false)
    {
        if (ChatKey is not null && All.All(f => f.ChatKey != ChatKey)) { ChatKey = null; return; }
        var q = Query.Trim();
        var files = main.Library.FilesPath;
        var cards = All.Where(f => (ChatKey is null || f.ChatKey == ChatKey) && (q.Length == 0 || f.Plain.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                || f.Author.Contains(q, StringComparison.CurrentCultureIgnoreCase) || f.ChatName.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                || f.Media?.Title.Contains(q, StringComparison.CurrentCultureIgnoreCase) == true || f.Media?.Poll?.Answers?.Any(a => a.Text.Contains(q, StringComparison.CurrentCultureIgnoreCase)) == true)).OrderBy(f => f.Added).ToList();
        if (main.Settings.FavoritesOldestLast) cards.Reverse();
        var had = Cards.ToDictionary(c => (c.Item.ChatKey, c.Item.MessageId));
        var want = cards.Select(f =>
        {
            var node = main.Library.Current.FindChat(f.ChatKey)?.Node;
            var card = new FavoriteCard
            {
                Item = f, IsGone = node is null && !main.OpenKeys.Contains(f.ChatKey),
                Face = node is not null ? main.Sidebar.FaceOf(node) : new Face(new Participant("f", f.ChatName).Initials, f.ChatColor, f.ChatLook, Files: files),
                PicturePath = FavoriteFiles.PathOf(f, f.Media?.Picture, files), FilePath = FavoriteFiles.PathOf(f, f.Media?.File, files),
            };
            return had.TryGetValue((f.ChatKey, f.MessageId), out var old) && old.Item.Id == f.Id && old.IsGone == card.IsGone && old.Face == card.Face && old.PicturePath == card.PicturePath && old.FilePath == card.FilePath && old.Item.Added == f.Added ? old : card;
        }).ToList();
        Cards = want;
        if (fromEnd) { hidden = Math.Max(0, Cards.Count - Portion); Shown.Clear(); }
        Show();
        foreach (var p in new[] { nameof(Subtitle), nameof(IsEmpty), nameof(NothingFound), nameof(Chips), nameof(HasChips) }) OnPropertyChanged(p);
    }

    [RelayCommand] async Task Link(string? url) { if (!string.IsNullOrEmpty(url)) await main.Platform.OpenUrlAsync(url); }
    [RelayCommand] void Reveal(FavoriteCard? c) { if (c is not null) c.Revealed = true; }
    [RelayCommand] void Pick(FavoriteChip? c) => ChatKey = c?.Key;
    [RelayCommand] void Close() => main.IsFavoritesOpen = false;
    [RelayCommand] Task Show(FavoriteCard? c) => c is null ? Task.CompletedTask : main.ShowFavoriteAsync(c.Item);
    [RelayCommand] void Remove(FavoriteCard? c) { if (c is not null) main.RemoveFavorite(c.Item); }

    [RelayCommand]
    async Task OpenFile(FavoriteCard? c)
    {
        if (c?.FilePath is not { } path) return;
        try
        {
            UnsafeFile.Check(path);
            if (main.Settings.ConfirmOpen && !await main.ConfirmOpenAsync(c.FileTitle)) return;
            await main.Platform.OpenLocalAsync(path);
        }
        catch (UnsafeFile e) { main.Error = e.Message; }
    }
}

/* Окно «Изменить вид»: цвет, значок или своя картинка. Ничего не сохраняется, пока не нажали «Готово» */
public sealed partial class LookViewModel : ViewModelBase
{
    public const int Colors = 8;
    public static readonly string[] IconKeys = ["IcStar", "IcBook", "IcCap", "IcWork", "IcHome", "IcHeart", "IcGame", "IcMusic", "IcCode", "IcPlane", "IcNews", "IcChat"];

    readonly MainViewModel main;
    readonly string id;
    readonly Face plain;

    public LookViewModel(MainViewModel main, LibraryNode node)
    {
        (this.main, id) = (main, node.Id);
        plain = main.Sidebar.FaceOf(node) with { IsExpanded = false };
        Name = node.Chat?.Name ?? node.Folder!;
        IsFolder = node.IsFolder;
        Look = node.Look ?? new Look();
    }

    public string Name { get; }
    public bool IsFolder { get; }
    public string Note => IsFolder ? "вид папки" : "только в Teletome, в самом Telegram ничего не изменится";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Face)), NotifyPropertyChangedFor(nameof(ColorChoices)), NotifyPropertyChangedFor(nameof(IconChoices)), NotifyPropertyChangedFor(nameof(ImageTitle))]
    public partial Look Look { get; set; }

    /* Новая картинка лежит в папке программы сразу, но под временным именем: не выбрали «Готово» - её уберёт уборка */
    public Face Face => plain with { Look = Look };
    public string ImageTitle => Look.Image is null ? "Своя картинка" : "Другая картинка";
    public sealed record ColorChoice(int Index, bool IsOn);
    public sealed record IconChoice(string? Key, bool IsOn, Avalonia.Media.Geometry? Data, string? Letters);
    public IReadOnlyList<ColorChoice> ColorChoices => Enumerable.Range(0, Colors).Select(i => new ColorChoice(i, Look.Color == i && Look.Image is null)).ToList();
    public IReadOnlyList<IconChoice> IconChoices => [new(null, Look.Icon is null && Look.Image is null, IsFolder ? InfoViewModel.Icon("IcFolder") : null, IsFolder ? null : plain.Initials),
        .. IconKeys.Select(k => new IconChoice(k, Look.Icon == k && Look.Image is null, InfoViewModel.Icon(k), null))];

    [RelayCommand] void PickColor(ColorChoice? c) { if (c is not null) Look = Look with { Color = c.Index, Image = null }; }
    [RelayCommand] void PickIcon(IconChoice? c) { if (c is not null) Look = Look with { Icon = c.Key, Image = null }; }

    [RelayCommand]
    async Task PickImage()
    {
        try
        {
            if (await main.Platform.PickImageAsync() is not { } picked) return;
            await using var source = picked;
            Look = Look with { Image = await Task.Run(() => Save(source)) };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            main.Error = "Эта картинка не открылась: " + e.Message;
        }
    }

    /* Уменьшенная квадратная копия: исходный файл потом можно удалить, а большой снимок не грузит список */
    string Save(Stream source)
    {
        const int Side = 256;
        using var memory = new MemoryStream();
        source.CopyTo(memory);
        if (memory.Length > 60L << 20) throw new IOException("файл больше 60 МБ");
        memory.Position = 0;
        using var full = new Bitmap(memory);
        if (full.PixelSize.Width < 1 || full.PixelSize.Height < 1) throw new ArgumentException("пустая картинка");
        var k = (double)Side / Math.Min(full.PixelSize.Width, full.PixelSize.Height);
        using var small = k < 1 ? full.CreateScaledBitmap(new Avalonia.PixelSize(Math.Max(Side, (int)(full.PixelSize.Width * k)), Math.Max(Side, (int)(full.PixelSize.Height * k))), BitmapInterpolationMode.HighQuality) : null;
        var dir = Path.Combine(main.Library.FilesPath, "looks");
        PrivateFiles.CreateDirectory(dir);
        var name = Guid.NewGuid().ToString("N") + ".png";
        using var file = PrivateFiles.Create(Path.Combine(dir, name));
        (small ?? full).Save(file, new PngBitmapEncoderOptions());
        return name;
    }

    [RelayCommand] void Reset() => Look = IsFolder ? new Look(0) : new Look();
    [RelayCommand] void Cancel() => main.Look = null;

    [RelayCommand]
    void Done()
    {
        var look = Look.IsEmpty ? null : Look;
        main.Look = null;
        main.Change(l =>
        {
            if (l.Find(id) is not { } p) return;
            p.Node.Look = look;
            // Избранное помнит вид чата: он останется и после того, как чат уберут из списка
            if (p.Node.Chat is { } c) for (var i = 0; i < l.Favorites.Count; i++) if (l.Favorites[i].ChatKey == c.Key) l.Favorites[i] = l.Favorites[i] with { ChatLook = look };
        });
    }
}
