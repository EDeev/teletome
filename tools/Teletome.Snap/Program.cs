using Avalonia;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Teletome.App;
using Teletome.App.Services;
using Teletome.App.ViewModels;
using Teletome.App.Views;
using Teletome.Core;

/* Снимки экрана Teletome без дисплея.
     dotnet run --project tools/Teletome.Snap -- --out <файл.png> [--chat <папка|zip>] [--add <ещё экспорт>] [--theme light|dark]
        [--device desktop|phone] [--width 1280] [--height 800] [--me <часть имени>] [--search <текст>] [--from <часть имени>]
        [--calendar] [--tab 0..7] [--phone-tab 0..2] [--goto <id сообщения>] [--viewer] [--settings] [--help] [--noinfo]
        [--zoom 80..150] [--text 93|100|113|127] [--collapsed] [--stats [--stats-period all|30|2026-11] [--stats-compare] [--stats-filter]]
        [--loading] [--unpacked-question] [--touch] [--select-chars <сколько>]
   Без --chat — демо-чат. Настройки — во временной папке: настройки пользователя не трогаются */
static class Program
{
    static string Opt(string[] a, string n) => a.SkipWhile(x => x != "--" + n).Skip(1).FirstOrDefault() ?? "";
    static bool Flag(string[] a, string n) => a.Contains("--" + n);

    static int Main(string[] args)
    {
        var output = Opt(args, "out");
        if (output.Length == 0) { Console.Error.WriteLine("Нужен --out <файл.png>"); return 2; }
        var temp = Directory.CreateTempSubdirectory("teletome-snap-").FullName;
        App.Store = new SettingsStore(temp);
        Teletome.Core.ArchiveCache.Default = new Teletome.Core.ArchiveCache(Path.Combine(temp, "unpacked"));
        Teletome.Core.ArchiveCache.Saved = new Teletome.Core.ArchiveCache(Path.Combine(temp, "saved"));
        using var session = HeadlessUnitTestSession.StartNew(typeof(SnapApp));
        session.Dispatch(() =>
        {
            try { Render(args, output); }
            catch (Exception e) { Console.Error.WriteLine(e); }
        }, CancellationToken.None).GetAwaiter().GetResult();
        try { Directory.Delete(temp, true); } catch (IOException) { }
        Console.WriteLine(output);
        return 0;
    }

    static void Pump(int n = 4)
    {
        for (var i = 0; i < n; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    }

    static void Wait(Func<bool> done, int ms = 4000)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && clock.ElapsedMilliseconds < ms) { Pump(1); Thread.Sleep(10); }
    }

    static void Wait2(Task t) => Wait(() => t.IsCompleted, 10000);

    /* Придуманный список чатов, как в макете */
    static void SampleLibrary(MainViewModel main) => main.Change(l =>
    {
        ChatEntry E(string name, int color, string preview, int day, bool saved = false) => new() { Key = "group:" + name.GetHashCode(), Name = name, Color = color, Paths = ["/нет/" + name], Preview = preview, Opened = DateTime.Now, Last = new DateTime(2026, 12, day), Origin = saved ? ["/нет"] : null, SavedBytes = saved ? 188743680 : 0 };
        var other = l.AddFolder("Отдых", 2); other.Expanded = false;
        var study = l.AddFolder("Учёба", 0);
        var channels = l.AddFolder("Каналы вуза", 4, study.Id); channels.Expanded = false;
        foreach (var (n, f) in new[] { (E("Матанализ, вопросы", 1, "Тимур: А в билетах будут ряды?", 8, true), study), (E("Курсовой проект", 0, "Вера: Добавила поиск по датам", 12), study), (E("Новости факультета", 4, "Расписание зачётов на декабрь", 10), channels), (E("Походы", 3, "Лёша: Список снаряжения в закрепе", 2), other) })
            l.Move(l.AddChat(n).Id, f.Id, DropPlace.Into);
        l.Move(channels.Id, null, DropPlace.Into); l.Move(channels.Id, study.Id, DropPlace.Into); channels.Expanded = false;
        l.Pin(l.AddChat(E("Семья", 6, "Мама: Во сколько приедете?", 14)).Id, true);
        l.FindChat("group:" + "Курсовой проект".GetHashCode())!.Node.Look = new Look(4, "IcCap");
    });

    static void Render(string[] args, string output)
    {
        var dark = Opt(args, "theme") == "dark";
        var phone = Opt(args, "device") == "phone";
        var main = App.Main!;
        main.Settings.Theme = dark ? ThemeMode.Dark : ThemeMode.Light;
        App.ApplyTheme(main.Settings.Theme);
        var (w, h) = phone ? (390, 800) : (1280, 800);
        if (int.TryParse(Opt(args, "width"), out var ww)) w = ww;
        if (int.TryParse(Opt(args, "height"), out var hh)) h = hh;
        var window = new Avalonia.Controls.Window
        {
            Width = w, Height = h, Content = new MainView { DataContext = main },
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        window.Show();
        Pump();

        var chat = Opt(args, "chat");
        if (!Flag(args, "empty"))
        {
            if (chat.Length == 0) main.OpenDemoCommand.Execute(null);
            else
            {
                var paths = new List<string> { chat };
                for (var i = 0; i < args.Length - 1; i++) if (args[i] == "--add") paths.Add(args[i + 1]);
                _ = main.OpenPathsAsync(paths);
            }
            Wait(() => main.Current is not null && !main.IsLoading, 15000);
        }
        var c = main.Current;
        if (c is not null)
        {
            if (Opt(args, "me") is { Length: > 0 } me && c.Chat.Participants.FirstOrDefault(p => p.Name.Contains(me, StringComparison.CurrentCultureIgnoreCase)) is { } who) c.SetMe(who);
            if (Flag(args, "noinfo")) main.IsInfoOpen = false;
            if (int.TryParse(Opt(args, "tab"), out var tab)) c.Info.Tab = tab;
            if (int.TryParse(Opt(args, "goto"), out var id) && c.Chat.FindById(id) is { } m) c.GoToMessage(m.Index, remember: false);
            Pump(6);
            if (Opt(args, "from") is { Length: > 0 } from && c.Chat.Participants.FirstOrDefault(p => p.Name.Contains(from, StringComparison.CurrentCultureIgnoreCase)) is { } author)
                c.Search.FilterBy(author);
            if (Opt(args, "search") is { Length: > 0 } q) { c.Search.IsOpen = true; c.Search.Text = q; }
            if (Opt(args, "search").Length > 0 || Opt(args, "from").Length > 0) { Thread.Sleep(400); Pump(10); Thread.Sleep(200); Pump(10); }
            if (Flag(args, "calendar")) c.Calendar.OpenCommand.Execute(null);
            if (Flag(args, "viewer"))
            {
                var photo = c.Chat.Index.Media(Teletome.Core.MediaSection.Photos).OfType<Teletome.Core.Model.MediaMessage>().FirstOrDefault(x => !x.File.IsMissing);
                if (photo is not null) c.Viewer = new MediaViewerViewModel(c, photo);
            }
            if (Flag(args, "autoplay-list"))
                foreach (var it in c.Feed.OfType<MessageItem>().Where(x => x.Media is PictureVm { CanAutoplay: true }))
                    Console.Error.WriteLine($"autoplay candidate №{it.Message.Id} {it.Message.Kind}");
            if (Flag(args, "autoplay-wait"))
            {
                Wait(() => c.Feed.OfType<MessageItem>().Any(x => x.Media is PictureVm { IsLive: true }), 6000);
                Console.Error.WriteLine("live: " + string.Join(", ", c.Feed.OfType<MessageItem>().Where(x => x.Media is PictureVm { IsLive: true }).Select(x => "№" + x.Message.Id)));
            }
            if (int.TryParse(Opt(args, "phone-tab"), out var pt)) main.PhoneTab = pt;
            if (Opt(args, "profile") is { Length: > 0 } prof && c.Info.People.FirstOrDefault(p => p.Person.Name.Contains(prof, StringComparison.CurrentCultureIgnoreCase)) is { } pr)
            { c.Info.OpenProfileCommand.Execute(pr); Thread.Sleep(400); Pump(6); }
            if (Flag(args, "voice"))
            {
                var row = c.Feed.OfType<MessageItem>().FirstOrDefault(x => x.Media is AudioVm { IsVoice: true });
                if (row is not null)
                {
                    c.GoToMessage(row.MessageIndex, remember: false);
                    Pump(6);
                    c.OpenMediaCommand.Execute(row);
                    var a = (AudioVm)row.Media!;
                    for (var t = 0; t < 30; t++) { Thread.Sleep(100); Pump(2); if (t % 5 == 0) Console.Error.WriteLine($"  t={t * 100}ms player {c.Player.TimeMs} pos {c.Player.Position:0.00} playing {c.Player.IsPlaying}"); }
                    Console.Error.WriteLine($"voice: playing {a.IsPlaying}, progress {a.Progress:0.00}, elapsed {a.Elapsed}, player {c.Player.TimeMs}/{c.Player.LengthMs} err {c.Player.Error}");
                }
            }
            if (Flag(args, "video"))
            {
                var v = c.Chat.Messages.OfType<Teletome.Core.Model.MediaMessage>().FirstOrDefault(x => x.Kind == Teletome.Core.Model.MessageKind.Video && !x.File.IsMissing);
                if (v is not null) c.Video = new VideoViewerViewModel(c, v);
                Console.Error.WriteLine($"player available: {Teletome.App.Services.Player.Available} {Teletome.App.Services.Player.Problem}");
                Wait(() => c.Player.Frame is not null, 6000);
                Thread.Sleep(1200); Pump(6);
                Console.Error.WriteLine($"frame: {c.Player.Frame is not null}, playing {c.Player.IsPlaying}, time {c.Player.TimeMs}/{c.Player.LengthMs}, err {c.Player.Error}");
            }
            if (Flag(args, "stats"))
            {
                c.IsStatsOpen = true;
                if (Opt(args, "stats-person") is { Length: > 0 } sp && c.Stats!.People.FirstOrDefault(x => x.Name.Contains(sp, StringComparison.CurrentCultureIgnoreCase)) is { } pick) c.Stats.Person = pick;
                if (Opt(args, "stats-period") is { Length: > 0 } per) c.Stats!.PeriodKey = per;
                if (Flag(args, "stats-compare")) c.Stats!.Compare = true;
                if (Flag(args, "stats-filter")) c.Stats!.IsFilterOpen = true;
                Thread.Sleep(300); Pump(4);
                Wait(() => c.Stats is { IsBusy: false, Stats: not null }, 8000);
                if (Opt(args, "poster") is { Length: > 0 } poster)
                {
                    for (var i = 0; i < 20; i++) { Pump(2); Thread.Sleep(20); }
                    foreach (var sv in window.GetVisualDescendants().OfType<StatsView>().Take(1)) { using var f = File.Create(poster); sv.SavePoster(f); }
                }
                if (int.TryParse(Opt(args, "scroll"), out var sc))
                    foreach (var sv in window.GetVisualDescendants().OfType<Avalonia.Controls.ScrollViewer>().Where(x => x.Name == "Scroll")) { Pump(4); sv.Offset = new Avalonia.Vector(0, sc); }
            }
        }
        if (int.TryParse(Opt(args, "zoom"), out var zoom)) { main.Settings.Zoom = zoom; App.ApplyDisplay(main.Settings); main.SettingsPage.ZoomIndex = main.SettingsPage.ZoomIndex; Pump(6); }
        if (int.TryParse(Opt(args, "text"), out var text)) { main.Settings.TextScale = text; main.SettingsPage.TextScaleIndex = main.SettingsPage.TextScaleIndex; Pump(6); }
        if (Flag(args, "collapsed")) { main.IsSideCollapsed = true; Pump(4); }
        if (int.TryParse(Opt(args, "date-format"), out var df)) { main.SettingsPage.DateFormatIndex = df; Pump(4); }
        if (Flag(args, "settings")) main.IsSettingsOpen = true;
        if (Flag(args, "open-question")) main.OpenQuestion = "«Схема БД.pdf» откроется в программе, которая открывает такие файлы в системе.";
        if (Flag(args, "library")) SampleLibrary(main);
        if (Flag(args, "favorites")) { foreach (var m in c!.Chat.Messages.Where(x => !x.IsService).TakeLast(int.Parse(Opt(args, "favorites") is { Length: > 0 } fn && char.IsDigit(fn[0]) ? fn : "4"))) Wait2(main.AddFavoritesAsync(c, [m])); main.IsFavoritesOpen = !Flag(args, "marks"); Pump(6); }
        if (Flag(args, "look")) main.Look = new LookViewModel(main, main.Library.Current.All().First(x => x.Node.IsFolder == Flag(args, "folder")).Node);
        if (Flag(args, "move")) main.Sidebar.AskMoveCommand.Execute(main.Sidebar.Rows.Last(r => r.IsChat));
        if (Flag(args, "list")) { main.Current = null; Pump(4); }
        if (Flag(args, "toast")) main.ShowToast("Папка удалена, чаты остались в списке", "Вернуть", () => { });
        if (Flag(args, "menu")) main.IsMenuOpen = true;
        if (Flag(args, "unpacked-question"))
            main.Unpacked = new UnpackedQuestion("Убрать чат из списка?", "«Библиотека шарписта» открыт из архива .7z. Распакованная копия занимает 625 МБ в папке программы.",
                "Сам архив останется на месте. Если удалить копию, при следующем открытии он распакуется заново.", "Удалить копию", "Оставить копию");
        if (Flag(args, "loading"))
            (main.LoadTitle, main.LoadText, main.LoadHint, main.LoadProgress, main.CanCancelLoad, main.IsLoading) =
                ("Telegram - 'Библиотека шарписта' - ChatExport_2026-10-31 (html + json).7z", "Распаковываю: 262,4 МБ из 625 МБ", "Архив распаковывается один раз, потом чат будет открываться сразу", 0.42, true, true);
        if (int.TryParse(Opt(args, "select-chars"), out var chars))
        {
            Pump(6);
            var t = window.GetVisualDescendants().OfType<Teletome.App.Controls.RichText>().Where(x => x.IsEffectivelyVisible && x.Bounds.Height > 0)
                .OrderBy(x => Math.Abs((x.TranslatePoint(new Avalonia.Point(0, 0), window)?.Y ?? 0) - 250)).First();
            if (Flag(args, "touch")) Teletome.App.Controls.TouchSelection.Start(t, chars);
            else (t.SelectionStart, t.SelectionEnd) = (0, chars);
            Pump(6);
        }
        if (double.TryParse(Opt(args, "settings-scroll"), out var ss))
        {
            Pump(6);
            foreach (var sv in window.GetVisualDescendants().OfType<Avalonia.Controls.ScrollViewer>()) sv.Offset = sv.FindAncestorOfType<Avalonia.Controls.Border>() is { } && sv.Extent.Height > 900 ? new Avalonia.Vector(0, ss) : sv.Offset;
        }
        if (Flag(args, "help")) main.IsHelpOpen = true;
        // Картинки грузятся в фоне — дать им время
        for (var i = 0; i < 30; i++) { Pump(2); Thread.Sleep(30); }
        if (double.TryParse(Opt(args, "scale"), System.Globalization.CultureInfo.InvariantCulture, out var k) && k > 0)
        {
            using var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)(w * k), (int)(h * k)), new Vector(96 * k, 96 * k));
            rtb.Render(window);
            rtb.Save(output, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
        else
        {
            using var frame = window.CaptureRenderedFrame();
            frame?.Save(output, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
        window.Close();
    }
}

public class SnapApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
