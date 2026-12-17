using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Teletome.App.Controls;
using Teletome.App.Services;
using Teletome.App.ViewModels;
using Teletome.App.Views;
using Teletome.Core;

namespace Teletome.Tests;

public static class UiApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/* Окно целиком без экрана: настоящие нажатия мыши и клавиши. Проверяется то, что не видно по моделям: выделение, меню, ширина */
[CollectionDefinition("ui", DisableParallelization = true)]
public sealed class UiCollection;

[Collection("ui")]
public sealed class UiTests : IDisposable
{
    static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(UiApp));
    readonly string root = Directory.CreateTempSubdirectory("teletome-ui-").FullName;
    static CancellationToken Ct => TestContext.Current.CancellationToken;
    public void Dispose() => Directory.Delete(root, true);

    static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    string Chat(string type, object[] messages, params (string Path, byte[] Bytes)[] files)
    {
        var dir = Chat(type, messages);
        foreach (var (path, bytes) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, path))!);
            File.WriteAllBytes(Path.Combine(dir, path), bytes);
        }
        return dir;
    }

    string Chat(string type, params object[] messages)
    {
        var dir = Path.Combine(root, "chat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "result.json"), JsonSerializer.Serialize(new { name = "Чат", type, id = 5, messages }));
        return dir;
    }

    static object Text(int id, object text) => new Dictionary<string, object>
    {
        ["id"] = id, ["type"] = "message", ["date"] = $"2026-01-01T10:{id:00}:00", ["from"] = "Анна", ["from_id"] = "user1", ["text"] = text,
        ["text_entities"] = text is string s ? new object[] { new { type = "plain", text = s } } : text,
    };

    static void Pump(int n = 6) { for (var i = 0; i < n; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } }

    static void Wait(Func<bool> done)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done()) { Assert.True(clock.ElapsedMilliseconds < 10_000, "не дождались"); Pump(1); Thread.Sleep(5); }
        Pump();
    }

    Task Run(string path, Action<Window, MainViewModel> body, double width = 1200) => Session.Dispatch(() =>
    {
        var was = ArchiveCache.Default;
        ArchiveCache.Default = new ArchiveCache(Path.Combine(root, "unpacked"));
        ArchiveCache.Saved = new ArchiveCache(Path.Combine(root, "saved"));
        var store = new SettingsStore(Path.Combine(root, "settings"));
        Window? window = null;
        var main = new MainViewModel(store, new TopLevelPlatform(() => window));
        window = new Window { Width = width, Height = 800, Content = new MainView { DataContext = main } };
        window.Show();
        Pump();
        try
        {
            _ = main.OpenPathsAsync([path]);
            Wait(() => main.Current is not null && !main.IsLoading);
            body(window, main);
        }
        finally { window.Close(); ArchiveCache.Default = was; }
    }, Ct);

    static RichText Find(Window w, string text) => w.GetVisualDescendants().OfType<RichText>().First(r => r.Spans!.Any(s => s.Text.Contains(text)));
    static Point At(RichText t, int position, Window w) => t.TranslatePoint(t.TextLayout.HitTestTextPosition(position) is var r ? new Point(r.X + 1, r.Center.Y) : default, w)!.Value;

    static void Drag(Window w, Point a, Point b)
    {
        w.MouseMove(a);
        w.MouseDown(a, MouseButton.Left);
        w.MouseMove(new Point((a.X + b.X) / 2, b.Y), RawInputModifiers.LeftMouseButton);
        w.MouseMove(b, RawInputModifiers.LeftMouseButton);
        w.MouseUp(b, MouseButton.Left);
        Pump();
    }

    static string? Clipboard(Window w)
    {
        Pump();
        var t = w.Clipboard!.TryGetTextAsync();
        Wait(() => t.IsCompleted);
        return t.Result;
    }

    [Fact]
    public Task Part_of_a_message_is_selected_and_copied() => Run(Chat("private_group", Text(1, "Встреча в четверг в 18:30 у входа")), (w, _) =>
    {
        var t = Find(w, "Встреча");
        Drag(w, At(t, 10, w), At(t, 17, w));
        Assert.Equal("четверг", t.SelectedText);
        Assert.NotNull(t.SelectionBrush);                // выделение видно, а не только копируется
        w.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        Assert.Equal("четверг", Clipboard(w));
        // выделить всё: хвост под время не попадает
        w.KeyPress(Key.A, RawInputModifiers.Control, PhysicalKey.A, "a");
        w.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        Assert.Equal("Встреча в четверг в 18:30 у входа", Clipboard(w));
    });

    [Theory]
    [InlineData("Встреча в четверг, в 18:30", 12, "четверг")]
    [InlineData("Встреча в четверг, в 18:30", 17, "в")]          // запятая - следующее слово
    [InlineData("Готово!!!", 8, "Готово")]                       // дальше слов нет - предыдущее
    [InlineData("из-за дождя", 1, "из-за")]
    [InlineData("👍🏽 да", 0, "👍🏽")]
    public void Word_under_finger(string text, int at, string word)
    {
        var (a, b) = TouchSelection.Word(text, at);
        Assert.Equal(word, text[a..b]);
    }

    [Fact]
    public Task Finger_selects_with_handles() => Run(Chat("private_group", Text(1, "Встреча в четверг в 18:30 у входа"), Text(2, "Второе сообщение")), (w, main) =>
    {
        var t = Find(w, "Встреча");
        Border[] Knobs() => w.GetVisualDescendants().OfType<Border>().Where(b => b.Width == 46 && b.Height == 46 && b.IsVisible && b.Parent is Avalonia.Controls.Primitives.OverlayLayer).ToArray();
        TouchSelection.Start(t, 12);
        Pump();
        Assert.Equal("четверг", t.SelectedText);
        Assert.Equal(2, Knobs().Length);
        // на телефоне текст получает фокус и теряет его, как только нажали на полоску: выделение должно остаться
        t.Focus();
        Pump();
        Assert.True(t.IsFocused);
        w.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Focusable).Focus();
        Pump();
        Assert.False(t.IsFocused);
        Assert.Equal("четверг", t.SelectedText);
        Assert.True(TouchSelection.IsOpen);
        // правую ручку - к слову «входа»: палец держит её под строкой
        var from = Knobs()[1].TranslatePoint(new Point(23, 14), w)!.Value;
        Drag(w, from, from + (At(t, 33, w) - At(t, 17, w)));
        Assert.Equal("четверг в 18:30 у входа", t.SelectedText);
        // полоска «Копировать»
        var copy = w.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, "Копировать") && b.IsEffectivelyVisible);
        var p = copy.TranslatePoint(new Point(20, 20), w)!.Value;
        w.MouseMove(p); w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); Pump();
        Assert.Equal("четверг в 18:30 у входа", Clipboard(w));
        Assert.False(TouchSelection.IsOpen);
        Assert.Empty(Knobs());
        // «Ещё» - меню сообщения, в нём и «Копировать выделенное»
        TouchSelection.Start(t, 2);
        Pump();
        var more = w.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, "Ещё") && b.Classes.Contains("selbar")).TranslatePoint(new Point(15, 20), w)!.Value;
        w.MouseMove(more); w.MouseDown(more, MouseButton.Left); w.MouseUp(more, MouseButton.Left); Pump();
        var menu = t.GetVisualAncestors().OfType<Control>().First(c => c.ContextMenu is not null).ContextMenu!;
        Assert.True(menu.IsOpen);
        Assert.Equal("Встреча", ((MessageItem)t.DataContext!).SelectedText);
        menu.Close();
        Pump();
        // нажатие мимо снимает
        TouchSelection.Start(t, 2);
        Pump();
        var other = At(Find(w, "Второе"), 3, w);
        w.MouseDown(other, MouseButton.Left); w.MouseUp(other, MouseButton.Left); Pump();
        Assert.False(TouchSelection.IsOpen);
        Assert.Equal("", t.SelectedText);
    });

    [Theory]
    [InlineData(100)]
    [InlineData(150)]
    public Task Finger_selection_survives_crossing_zoom_and_leaves_with_the_feed(int zoom) =>
        Run(Chat("private_group", Enumerable.Range(1, 12).Select(i => Text(i, i == 12 ? "раз два три" : "строка " + i)).ToArray()), (w, main) =>
        {
            main.SettingsPage.ZoomIndex = Array.IndexOf(SettingsViewModel.Zooms, zoom);
            Pump();
            main.Current!.GoToMessage(11, remember: false);
            Pump();
            var t = Find(w, "раз два три");
            Button Bar(string title) => w.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, title) && b.Classes.Contains("selbar"));
            void Press(Control c) { var p = c.TranslatePoint(new Point(12, 20), w)!.Value; w.MouseMove(p); w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); Pump(); }
            TouchSelection.Start(t, 5);
            Pump();
            Assert.True(Bar("Всё").IsEffectivelyVisible);          // последняя строка у нижнего края: при 150 % полоска пропадала
            (t.SelectionStart, t.SelectionEnd) = (11, 5);           // ручки скрещены
            t.SelectionEnd = 0;
            Pump();
            Press(Bar("Всё"));
            Assert.True(TouchSelection.IsOpen);
            Assert.Equal("раз два три", t.SelectedText);
            t.Focus();                                              // клавиши приходят туда, где фокус
            w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Pump();
            Assert.False(TouchSelection.IsOpen);
            // открыли другой раздел поверх ленты - выделение ушло вместе с ней
            TouchSelection.Start(t, 5);
            Pump();
            main.PhoneTab = 1;
            Pump();
            Assert.False(TouchSelection.IsOpen);
        }, 420);

    [Fact]
    public Task Right_click_offers_selected_text_and_link() => Run(Chat("private_group", Text(1, new object[]
    {
        new { type = "plain", text = "Расписание тут: " }, new { type = "link", text = "https://example.org/plan" }, new { type = "plain", text = " смотрите" },
    })), (w, main) =>
    {
        var t = Find(w, "Расписание");
        var item = main.Current!.Feed.OfType<MessageItem>().Single();
        Drag(w, At(t, 0, w), At(t, 10, w));
        void Right(Point p) { w.MouseDown(p, MouseButton.Right); w.MouseUp(p, MouseButton.Right); Pump(); }
        Right(At(t, 4, w));
        Assert.Equal("Расписание", item.SelectedText);
        Assert.Null(item.PressedLink);
        Assert.Equal("Расписание", t.SelectedText);      // меню открыто, а выделение видно
        w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Pump();
        Right(At(t, 20, w));
        Assert.Null(item.SelectedText);
        Assert.Equal("https://example.org/plan", item.PressedLink);
    });

    [Fact]
    public Task Hidden_text_is_not_copied_until_opened() => Run(Chat("private_group", Text(1, new object[]
    {
        new { type = "plain", text = "Убийца: " }, new { type = "spoiler", text = "дворецкий" }, new { type = "plain", text = "!" },
    })), (w, _) =>
    {
        var t = Find(w, "Убийца");
        Drag(w, At(t, 0, w), At(t, 18, w));
        w.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        Assert.Equal("Убийца: [скрытый текст]!", Clipboard(w));
        // «Копировать текст» и «Выделить текст» закрытое тоже не выдают
        var item = (MessageItem)t.DataContext!;
        var m = At(t, 2, w);
        w.MouseDown(m, MouseButton.Right); w.MouseUp(m, MouseButton.Right); Pump();
        Assert.Equal("Убийца: [скрытый текст]!", item.VisibleText);
        w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Pump();
        // обычное нажатие открывает, как раньше
        var p = At(t, 12, w);
        w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); Pump();
        Drag(w, At(t, 0, w), At(t, 18, w));
        w.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        Assert.Equal("Убийца: дворецкий!", Clipboard(w));
    });

    [Theory]
    [InlineData(360)]
    [InlineData(1200)]
    public Task Channel_post_fits_the_screen(double width) => Run(Chat("public_channel", Text(1, string.Join(" ", Enumerable.Repeat("длинный пост канала", 30))), Text(2, "коротко")), (w, _) =>
    {
        var bubbles = w.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("bubble")).ToList();
        Assert.Equal(2, bubbles.Count);
        foreach (var b in bubbles)
        {
            var x = b.TranslatePoint(new Point(b.Bounds.Width, 0), w)!.Value.X;
            Assert.True(x <= width, $"край поста {x} за экраном {width}");
        }
        Assert.Equal(bubbles[0].Bounds.Width, bubbles[1].Bounds.Width, 1);       // посты - ровной колонкой
        if (width > 1000) Assert.Equal(500, bubbles[0].Bounds.Width, 1);
    }, width);

    [Theory]
    [InlineData(100)]
    [InlineData(150)]
    public Task Attachments_fit_a_narrow_phone(int zoom)
    {
        object M(int id, Dictionary<string, object> more)
        {
            var m = new Dictionary<string, object> { ["id"] = id, ["type"] = "message", ["date"] = $"2026-01-01T10:{id:00}:00", ["from"] = "Канал", ["from_id"] = "channel5", ["text"] = "" };
            foreach (var (k, v) in more) m[k] = v;
            return m;
        }
        var dir = Chat("public_channel",
            M(1, new() { ["poll"] = new { question = "Когда удобнее собраться всей группой?", closed = false, total_voters = 3, answers = new[] { new { text = "В четверг вечером", voters = 2, chosen = true }, new { text = "В пятницу", voters = 1, chosen = false } } } }),
            M(2, new() { ["location_information"] = new { latitude = 55.7, longitude = 37.6 } }),
            M(3, new() { ["file"] = "(File not included. Change data exporting settings to download.)", ["file_name"] = "Очень длинное имя файла с расписанием.pdf", ["mime_type"] = "application/pdf" }),
            M(4, new() { ["file"] = "(File not included. Change data exporting settings to download.)", ["media_type"] = "voice_message", ["duration_seconds"] = 9, ["mime_type"] = "audio/ogg" }),
            M(5, new() { ["photo"] = "(File not included. Change data exporting settings to download.)", ["width"] = 1280, ["height"] = 720 }),
            M(6, new() { ["contact_information"] = new { first_name = "Анна", last_name = "Ветрова", phone_number = "+7 900 000-00-00" } }));
        return Run(dir, (w, main) =>
        {
            main.SettingsPage.ZoomIndex = Array.IndexOf(SettingsViewModel.Zooms, zoom);
            Pump();
            foreach (var row in main.Current!.Feed.OfType<MessageItem>())
            {
                main.Current.GoToMessage(row.MessageIndex, remember: false);
                Pump();
                var bubble = w.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("bubble") && b.DataContext == row);
                foreach (var v in bubble.GetVisualDescendants().OfType<Control>().Where(v => v.IsEffectivelyVisible && v.Bounds.Width > 0))
                {
                    var right = v.TranslatePoint(new Point(v.Bounds.Width, 0), bubble)!.Value.X;
                    Assert.True(right <= bubble.Bounds.Width + 0.5, $"сообщение {row.Message.Id}: {v.GetType().Name} выходит на {right - bubble.Bounds.Width:0} за пузырь");
                }
            }
        }, 330);
    }

    [Theory]
    [InlineData(390)]
    [InlineData(1200)]
    public Task Chat_opens_at_the_last_message_even_with_tall_pictures(double width)
    {
        // короткие строки вперемешку с высокими фото: средняя высота строки ничего не говорит о настоящей
        var messages = Enumerable.Range(1, 24).Select(i => i % 5 == 0 ? Text(i, "коротко") : (object)new Dictionary<string, object>
        {
            ["id"] = i, ["type"] = "message", ["date"] = $"2026-01-01T10:{i:00}:00", ["from"] = "Канал", ["from_id"] = "channel5", ["text"] = i % 2 == 0 ? string.Join(" ", Enumerable.Repeat("длинная подпись", 60)) : "",
            ["photo"] = "photos/p.png", ["width"] = 900, ["height"] = 1200,
        }).Append(Text(25, "самое последнее")).ToArray();
        return Run(Chat("public_channel", messages, ("photos/p.png", Png)), (w, main) =>
        {
            Pump(20);
            void AtEnd()
            {
                var feed = w.GetVisualDescendants().OfType<ListBox>().First(l => l.Name == "Feed");
                var bottom = Find(w, "самое последнее").TranslatePoint(new Point(0, 10), (ScrollViewer)feed.Scroll!)!.Value.Y;
                Assert.InRange(bottom, 0, ((ScrollViewer)feed.Scroll!).Viewport.Height);
            }
            AtEnd();
            main.Current!.GoToMessage(3, remember: false);
            Pump(20);
            Assert.Equal(3, main.Current.VisibleMessageIndex);
            var feed = w.GetVisualDescendants().OfType<ListBox>().First(l => l.Name == "Feed");
            var sv = (ScrollViewer)feed.Scroll!;
            double Middle() => feed.GetRealizedContainers().Where(c => c.DataContext is MessageItem { MessageIndex: 3 }).Select(c => c.TranslatePoint(new Point(0, c.Bounds.Height / 2), sv)!.Value.Y).Single();
            Assert.InRange(Middle(), sv.Viewport.Height / 2 - 2, sv.Viewport.Height / 2 + 2);
            main.Current.GoToEndCommand.Execute(null);
            Pump(20);
            AtEnd();
            // человек начал листать, пока переход ещё ждёт раскладки: назад не тянем
            var vm = main.Current;
            main.Current = null;
            Pump();
            main.Current = vm;
            feed = w.GetVisualDescendants().OfType<ListBox>().First(l => l.Name == "Feed");
            feed.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.PageUp });
            Pump(20);
            Assert.InRange(((ScrollViewer)feed.Scroll!).Offset.Y, 0, 5);
        }, width);
    }

    [Fact]
    public Task Pictures_off_screen_are_released() => Run(Chat("private_group", Enumerable.Range(1, 300).Select(i => (object)new Dictionary<string, object>
    {
        ["id"] = i, ["type"] = "message", ["date"] = new DateTime(2026, 1, 1).AddMinutes(i).ToString("s"), ["from"] = "Анна", ["from_id"] = "user1", ["text"] = "",
        ["photo"] = "photos/p.png", ["width"] = 64, ["height"] = 64,
    }).ToArray(), ("photos/p.png", Png)), (w, main) =>
    {
        var chat = main.Current!;
        int Held() => chat.Feed.OfType<MessageItem>().Count(m => m.Media is PictureVm { Image: not null });
        for (var i = 290; i > 0; i -= 12) { chat.GoToMessage(i, remember: false); Pump(); }
        Wait(() => Held() > 0);
        Assert.InRange(Held(), 1, 40);
    });

    [Fact]
    public Task Removing_a_chat_from_the_list_asks_about_the_unpacked_copy()
    {
        var archive = Path.Combine(root, "Чат.7z");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "archives", "export.7z"), archive);
        return Run(archive, (w, main) =>
        {
            Assert.Equal(archive, main.Library.Current.Chats.Single().Paths.Single());
            main.RemoveChatCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            Assert.Contains("останется на месте", main.Unpacked!.Hint);
            main.AnswerUnpackedCommand.Execute("");                             // передумали - всё на месте
            Pump();
            Assert.True(main.Sidebar.Rows.Single().IsOpen);
            Assert.Single(ArchiveCache.Default.Entries());
            File.Move(archive, archive + ".bak");                               // архива нет - копия единственная, об этом и говорим
            main.RemoveChatCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            Assert.Contains("единственная", main.Unpacked!.Hint);
            main.AnswerUnpackedCommand.Execute("");
            Pump();
            File.Move(archive + ".bak", archive);
            main.RemoveChatCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            main.AnswerUnpackedCommand.Execute("delete");
            Wait(() => ArchiveCache.Default.Entries().Count == 0);
            Assert.Empty(main.Sidebar.Rows);
            Assert.Empty(main.Library.Current.Nodes);
            Assert.True(File.Exists(archive));
        });
    }

    [Fact]
    public Task Long_section_draws_only_what_is_on_screen() =>
        Run(Chat("private_group", Enumerable.Range(1, 3000).Select(i => (object)new Dictionary<string, object>
        {
            ["id"] = i, ["type"] = "message", ["date"] = new DateTime(2026, 1, 1).AddMinutes(i * 20).ToString("s"), ["from"] = "Анна", ["from_id"] = "user1",
            ["text"] = "", ["text_entities"] = new object[] { new { type = "link", text = $"https://example.org/{i}" } },
        }).ToArray()), (w, main) =>
        {
            main.Current!.Info.Tab = 6;
            Pump();
            int Drawn() => w.GetVisualDescendants().OfType<Button>().Count(b => b.DataContext is LinkTile);
            Assert.InRange(Drawn(), 5, 100);                   // было 3000: окно замирало на секунды
            var scroll = w.GetVisualDescendants().OfType<InfoView>().First(v => v.IsEffectivelyVisible).GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "Body");
            Assert.True(scroll.Extent.Height > 50_000);
            scroll.Offset = new Vector(0, 40_000);
            Pump();
            Assert.InRange(Drawn(), 5, 100);
            main.Current.Info.Tab = 0;
            main.Current.Info.Tab = 6;
            Pump();
            Assert.Equal(0, scroll.Offset.Y);                  // раздел открывается с начала
        });

    [Fact]
    public Task Files_section_separates_missing_files()
    {
        object F(int id, string file) => new Dictionary<string, object>
        {
            ["id"] = id, ["type"] = "message", ["date"] = $"2026-01-01T10:{id:00}:00", ["from"] = "Анна", ["from_id"] = "user1", ["text"] = "",
            ["file"] = file, ["file_name"] = $"f{id}.pdf", ["mime_type"] = "application/pdf",
        };
        var dir = Chat("private_group", F(1, "files/f1.pdf"), F(2, "(File not included. Change data exporting settings to download.)"), F(3, "files/пропал.pdf"));
        Directory.CreateDirectory(Path.Combine(dir, "files"));
        File.WriteAllText(Path.Combine(dir, "files", "f1.pdf"), "x");
        return Run(dir, (_, main) =>
        {
            var info = main.Current!.Info;
            info.Tab = 3;
            Assert.True(info.HasFileFilter);
            string[] Names() => info.MediaGroups.SelectMany(g => g.Items).OfType<RowTile>().Select(r => $"{r.Title}:{r.IsMissing}").Order().ToArray();
            Assert.Equal(["f1.pdf:False", "f2.pdf:True", "f3.pdf:True"], Names());
            info.FilterFilesCommand.Execute("gone");
            Assert.Equal(["f2.pdf:True", "f3.pdf:True"], Names());
            info.FilterFilesCommand.Execute("here");
            Assert.Equal(["f1.pdf:False"], Names());
        });
    }

    // ---- 1.1: папки, избранное, вид, копия ----

    static Button RowButton(Window w, string name) => w.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Classes.Contains("row") && b.DataContext is SideRow r && r.Name == name);
    static Point Spot(Window w, string name, double part = 0.5) { var b = RowButton(w, name); return b.TranslatePoint(new Point(90, b.Bounds.Height * part), w)!.Value; }
    static string Names(MainViewModel m) => string.Join(" ", m.Sidebar.Rows.Select(r => new string('.', r.Depth) + r.Name));

    static void Fill(MainViewModel m) => m.Change(l =>
    {
        foreach (var n in new[] { "Г", "В", "Б" }) l.AddChat(new ChatEntry { Key = "group:" + n, Name = n, Paths = ["/нет/" + n] });
        l.AddFolder("Учёба", 0);
        l.AddFolder("Вуз", 1);
    });

    [Fact]
    public Task Rows_are_dragged_into_folders_and_between_rows() => Run(Chat("private_group", Text(1, "раз")), (w, main) =>
    {
        Fill(main);
        Pump();
        Assert.Equal("Вуз Учёба Б В Г Чат", Names(main));
        Drag(w, Spot(w, "Б"), Spot(w, "Учёба"));
        Assert.Equal("Вуз Учёба .Б В Г Чат", Names(main));
        Drag(w, Spot(w, "Вуз"), Spot(w, "Учёба"));                         // папка в папку
        Assert.Equal("Учёба .Б .Вуз В Г Чат", Names(main));
        Drag(w, Spot(w, "Г"), Spot(w, "В", 0.2));                          // между строками
        Assert.Equal("Учёба .Б .Вуз Г В Чат", Names(main));
        Drag(w, Spot(w, "Учёба"), Spot(w, "Вуз"));                         // внутрь самой себя нельзя
        Assert.Equal("Учёба .Б .Вуз Г В Чат", Names(main));
        Assert.Equal("Чат", main.Current!.Title);                           // перетаскивание ничего не открыло
        var p = Spot(w, "Учёба");
        w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); Pump();
        Assert.Equal("Учёба Г В Чат", Names(main));                         // обычное нажатие сворачивает папку
        // всё записано: новое окно видит то же
        Assert.Equal(["Б", "Вуз"], new LibraryStore(Path.Combine(root, "settings")).Load().Nodes[0].Children.Select(c => c.Chat?.Name ?? c.Folder));
    });

    [Fact]
    public Task New_folder_is_named_in_place_and_can_be_restored() => Run(Chat("private_group", Text(1, "раз")), (w, main) =>
    {
        Fill(main);
        main.Sidebar.AskMoveCommand.Execute(main.Sidebar.Rows.First(r => r.Name == "В"));
        Assert.Equal(["Вуз", "Учёба"], main.Sidebar.Move!.Folders.Select(f => f.Name));
        main.Sidebar.MoveToNewCommand.Execute(null);
        Pump();
        var box = w.GetVisualDescendants().OfType<TextBox>().Single(t => t.Classes.Contains("rename") && t.IsEffectivelyVisible);
        Assert.True(box.IsFocused);
        w.KeyTextInput("Сессия");
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Pump();
        Assert.Equal("Вуз Учёба Б Сессия .В Г Чат", Names(main));
        main.Sidebar.RemoveFolderCommand.Execute(main.Sidebar.Rows.First(r => r.Name == "Сессия"));
        Assert.Equal("Вуз Учёба Б В Г Чат", Names(main));
        main.RunToastCommand.Execute(null);                                  // «Вернуть»
        Assert.Equal("Вуз Учёба Б Сессия .В Г Чат", Names(main));
        main.Sidebar.Query = "вуз";
        Assert.Equal("Вуз", Names(main));
    });

    [Fact]
    public Task Favorites_are_added_shown_and_outlive_the_chat() => Run(Chat("private_group", Text(1, "Первое"), Text(2, "Второе")), (w, main) =>
    {
        var chat = main.Current!;
        Find(w, "Второе").Focus();
        chat.VisibleMessageIndex = 1;
        w.KeyPress(Key.D, RawInputModifiers.Control, PhysicalKey.D, "d");
        Wait(() => main.Library.Current.Favorites.Count == 1);
        var item = chat.Feed.OfType<MessageItem>().Last();
        Assert.True(item.IsFavorite);
        Assert.Equal("Убрать из избранного", item.FavoriteTitle);
        chat.Info.Tab = 8;
        Assert.Contains(chat.Info.SectionItems.OfType<RowTile>(), r => r.Title.Contains("Второе"));
        main.RunToastCommand.Execute(null);                                  // «Открыть»
        Pump();
        Assert.True(main.IsFavoritesOpen);
        Assert.Contains(w.GetVisualDescendants().OfType<RichText>().Where(r => r.IsEffectivelyVisible), r => r.ShownText == "Второе");
        main.Favorites.ShowCommand.Execute(main.Favorites.Cards.Single());
        Wait(() => !main.IsFavoritesOpen);
        Assert.Equal(1, chat.VisibleMessageIndex);
        main.RemoveChatCommand.Execute(main.Sidebar.Rows.Single());
        Wait(() => main.Sidebar.Rows.Count == 0);
        main.IsFavoritesOpen = true;
        Pump();
        Assert.True(main.Favorites.Cards.Single().IsGone);
        main.Favorites.RemoveCommand.Execute(main.Favorites.Cards.Single());
        Assert.True(main.Favorites.IsEmpty);
        main.RunToastCommand.Execute(null);
        Assert.Equal("Второе", main.Favorites.Cards.Single().Item.Plain);
    });

    [Fact]
    public Task Saved_copy_opens_after_the_source_is_deleted()
    {
        var dir = Chat("private_group", [Text(1, "Текст"), new Dictionary<string, object> { ["id"] = 2, ["type"] = "message", ["date"] = "2026-01-01T11:00:00", ["from"] = "Анна", ["from_id"] = "user1", ["text"] = "", ["photo"] = "photos/p.png", ["width"] = 1, ["height"] = 1 }], ("photos/p.png", Png));
        return Run(dir, (_, main) =>
        {
            main.Current!.GoToMessage(0, remember: false);
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            Assert.Null(main.Error);
            var entry = main.Library.Current.Chats.Single();
            Assert.Equal([dir], entry.Origin!);
            Directory.Delete(dir, true);
            Assert.True(main.Current!.Chat.Exists(((Core.Model.MediaMessage)main.Current.Chat.Messages[1]).File));     // открытый чат уже читает копию
            main.CloseChatCommand.Execute(main.Sidebar.Rows.Single());
            Assert.Null(main.Current);
            main.Sidebar.OpenCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Current is not null && !main.IsLoading);
            Assert.True(main.Sidebar.Rows.Single().IsSaved);
            // исходной папки нет: об этом сказано, а «Оставить» ничего не меняет
            main.DropCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            Assert.Contains("единственная", main.Unpacked!.Hint);
            main.AnswerUnpackedCommand.Execute("keep");
            Pump();
            Assert.Single(ArchiveCache.Saved.Entries());
            main.RemoveChatCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            Assert.False(main.Unpacked!.HasKeep);
            main.AnswerUnpackedCommand.Execute("delete");
            Wait(() => ArchiveCache.Saved.Entries().Count == 0);
            Assert.Empty(main.Library.Current.Nodes);
        });
    }

    [Fact]
    public Task Saved_7z_is_not_cleaned_and_can_be_let_go()
    {
        var archive = Path.Combine(root, "Чат.7z");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "archives", "export.7z"), archive);
        return Run(archive, (_, main) =>
        {
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            Assert.Empty(ArchiveCache.Saved.Entries());                      // второй раз не копируется: распакованное уже у нас
            Assert.True(ArchiveCache.Default.Entries().Single().Keep);
            main.CloseChatCommand.Execute(main.Sidebar.Rows.Single());
            main.SettingsPage.ClearUnpackedCommand.Execute(null);
            Wait(() => main.Error is not null || main.Unpacked is not null);
            Assert.Null(main.Unpacked);                                      // чистить нечего: сохранённое не в счёт
            main.DropCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            main.AnswerUnpackedCommand.Execute("delete");
            Wait(() => !main.Sidebar.Rows.Single().IsSaved);
            Assert.Equal([archive], main.Library.Current.Chats.Single().Paths);
            Wait(() => !ArchiveCache.Default.Entries().Single().Keep);
        });
    }

    [Fact]
    public Task Copy_with_one_more_export_goes_back_to_both_sources()
    {
        var (a, b) = (Chat("private_group", Text(1, "раз")), Chat("private_group", Text(1, "раз"), Text(2, "два")));
        return Run(a, (_, main) =>
        {
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            var first = main.Library.Current.Chats.Single().Paths.Single();
            var merged = main.OpenPathsAsync([first, b], replacing: main.Current);
            Wait(() => merged.IsCompleted);
            Assert.False(main.Sidebar.Rows.Single().IsSaved);                     // новая выгрузка ещё не скопирована
            main.SaveCopyCommand.Execute(null);
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            Assert.Null(main.Error);
            var entry = main.Library.Current.Chats.Single();
            Assert.Equal([a, b], entry.Origin!);                                   // а не путь первой копии
            Assert.Equal(first, entry.Paths[0]);
            Assert.Equal(2, ArchiveCache.Saved.Entries().Count);
            main.DropCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            Assert.Contains("исходной выгрузки", main.Unpacked!.Hint);
            main.AnswerUnpackedCommand.Execute("delete");
            Wait(() => main.Current is not null && !main.IsLoading && ArchiveCache.Saved.Entries().Count == 0);
            Assert.Equal([a, b], main.Library.Current.Chats.Single().Paths);
            Assert.Equal(2, main.Current!.Chat.Messages.Count);
        });
    }

    [Fact]
    public Task Copy_is_made_from_the_listed_export_and_other_windows_are_respected()
    {
        var (a, b) = (Chat("private_group", Text(1, "раз")), Chat("private_group", Text(1, "раз"), Text(2, "два")));
        return Run(a, (_, main) =>
        {
            var second = main.OpenPathsAsync([b]);
            Wait(() => main.MergeQuestion is not null);
            main.AnswerMergeCommand.Execute("no");                                 // обе выгрузки открыты рядом
            Wait(() => second.IsCompleted);
            Assert.Equal([b], main.Library.Current.Chats.Single().Paths);
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            // пока копируем, другое окно добавило к чату выгрузку
            var other = new LibraryStore(Path.GetDirectoryName(main.Library.FilePath)!);
            other.Load();
            other.Update(l => { var n = l.Nodes.Single(); n.Chat = n.Chat! with { Paths = [a, b] }; });
            Wait(() => !main.IsLoading && main.Error is not null);
            Assert.Contains("другом окне", main.Error);
            Assert.Equal([a, b], main.Library.Current.Chats.Single().Paths);
            Wait(() => ArchiveCache.Saved.Entries().Count == 0);
            main.Error = null;
            other.Update(l => { var n = l.Nodes.Single(); n.Chat = n.Chat! with { Paths = [b] }; });
            main.RefreshLibrary();
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            Assert.Equal([b], main.Library.Current.Chats.Single().Origin!);
            Assert.Contains("два", File.ReadAllText(Path.Combine(ArchiveCache.Saved.Entries().Single().ExportFolder, "result.json")).Replace("\\u0434\\u0432\\u0430", "два"));
        });
    }

    [Fact]
    public Task Opening_the_source_again_does_not_lose_the_copy()
    {
        var (a, b) = (Chat("private_group", Text(1, "раз")), Chat("private_group", Text(1, "раз"), Text(2, "два")));
        return Run(a, (_, main) =>
        {
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            var copy = main.Library.Current.Chats.Single().Paths;
            foreach (var path in new[] { a, b })
            {
                main.CloseChatCommand.Execute(null);
                main.Toast = null;
                var t = main.OpenPathsAsync([path]);
                Wait(() => t.IsCompleted);
                Assert.Equal(copy, main.Library.Current.Chats.Single().Paths);
                Assert.Equal(path == b, main.Toast is not null);
            }
            // строка списка ведёт к копии, а не к другой открытой выгрузке
            var copyOpened = main.OpenChatAsync(main.Sidebar.Rows.Single().Key!);
            Wait(() => main.MergeQuestion is not null);
            main.AnswerMergeCommand.Execute("no");
            Wait(() => copyOpened.IsCompleted);
            Assert.Single(main.Current!.Chat.Messages);
            main.CloseChatCommand.Execute(null);
            Assert.Equal(2, main.Current!.Chat.Messages.Count);
            // по прежнему пути лежит уже другая выгрузка: строка всё равно ведёт к копии
            File.Copy(Path.Combine(b, "result.json"), Path.Combine(a, "result.json"), overwrite: true);
            main.CloseChatCommand.Execute(null);
            var changed = main.OpenPathsAsync([a]);
            Wait(() => changed.IsCompleted);
            Assert.Equal(2, main.Current!.Chat.Messages.Count);
            copyOpened = main.OpenChatAsync(main.Sidebar.Rows.Single().Key!);
            Wait(() => main.MergeQuestion is not null);
            main.AnswerMergeCommand.Execute("no");
            Wait(() => copyOpened.IsCompleted);
            Assert.Single(main.Current!.Chat.Messages);
            while (main.Current is not null) main.CloseChatCommand.Execute(null);
            var again = main.OpenPathsAsync([b]);
            Wait(() => again.IsCompleted);
            main.RunToastCommand.Execute(null);                                    // «Склеить с ней»
            Wait(() => main.Library.Current.Chats.Single().Paths.Count == 2 && !main.IsLoading);
            Assert.Equal([copy[0], b], main.Library.Current.Chats.Single().Paths);
        });
    }

    [Fact]
    public Task Cancelled_copy_does_not_undo_the_one_saved_in_another_window()
    {
        var archive = Path.Combine(root, "Чат.7z");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "archives", "export.7z"), archive);
        return Run(archive, (_, main) =>
        {
            var unpacked = ArchiveCache.Default.Entries().Single();
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            // другое окно тем временем сохранило тот же чат
            var other = new LibraryStore(Path.GetDirectoryName(main.Library.FilePath)!);
            other.Load();
            other.Update(l =>
            {
                ArchiveCache.Default.SetKeep(unpacked, true);
                var n = l.Nodes.Single();
                n.Chat = n.Chat! with { Origin = [archive], Paths = [unpacked.Folder], SavedBytes = 1 };
            });
            Wait(() => !main.IsLoading && main.Error is not null);
            Assert.True(main.Library.Current.Chats.Single().IsSaved);
            Assert.True(ArchiveCache.Default.Entries().Single().Keep);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Mark_of_a_copy_is_taken_off_only_after_the_list_is_written(bool dropping)
    {
        var archive = Path.Combine(root, "Чат.7z");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "archives", "export.7z"), archive);
        return Run(archive, (_, main) =>
        {
            var gate = Path.Combine(Path.GetDirectoryName(main.Library.FilePath)!, "library.lock");
            FileStream Busy() => new(gate, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);     // другое окно долго пишет список
            if (!dropping)
            {
                using (Busy())
                {
                    main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
                    Wait(() => !main.IsLoading && main.Error is not null);
                }
                Assert.False(main.Sidebar.Rows.Single().IsSaved);
                Assert.True(ArchiveCache.Default.Entries().Single().Keep);       // кто ещё её сохранил, неизвестно - оставляем
                return;
            }
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            main.DropCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            using (Busy())
            {
                main.AnswerUnpackedCommand.Execute("delete");
                Wait(() => main.Error is not null);
                Pump();
            }
            Assert.True(main.Sidebar.Rows.Single().IsSaved);
            Assert.True(ArchiveCache.Default.Entries().Single().Keep);
        });
    }

    [Fact]
    public Task Copy_changed_during_the_question_is_not_deleted()
    {
        var (a, b) = (Chat("private_group", Text(1, "раз")), Chat("private_group", Text(1, "раз"), Text(2, "два")));
        return Run(a, (_, main) =>
        {
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            var copy = main.Library.Current.Chats.Single().Paths.Single();
            main.DropCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            var other = new LibraryStore(Path.GetDirectoryName(main.Library.FilePath)!);
            other.Load();
            other.Update(l => { var n = l.Nodes.Single(); n.Chat = n.Chat! with { Paths = [copy, b], Origin = null }; });
            main.AnswerUnpackedCommand.Execute("delete");
            Wait(() => main.Error is not null);
            Assert.Equal([copy, b], main.Library.Current.Chats.Single().Paths);
            Assert.Single(ArchiveCache.Saved.Entries());
            // список не записывается (его ведёт более новая версия) - копия тоже остаётся
            main.Error = null;
            File.WriteAllText(main.Library.FilePath, File.ReadAllText(main.Library.FilePath).Replace("\"Format\": 1", "\"Format\": 99"));
            main.RemoveChatCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            main.AnswerUnpackedCommand.Execute("delete");
            Wait(() => main.Error is not null && main.Sidebar.Rows.Count == 1);
            Assert.Single(ArchiveCache.Saved.Entries());
        });
    }

    [Fact]
    public Task Vanished_7z_is_not_promised_to_stay()
    {
        var archive = Path.Combine(root, "Чат.7z");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Data", "archives", "export.7z"), archive);
        return Run(archive, (_, main) =>
        {
            main.SaveCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Sidebar.Rows.Single().IsSaved && !main.IsLoading);
            File.Delete(archive);
            main.DropCopyCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            Assert.Contains("единственная", main.Unpacked!.Hint);
            main.AnswerUnpackedCommand.Execute("keep");
            Pump();
            main.RemoveChatCommand.Execute(main.Sidebar.Rows.Single());
            Wait(() => main.Unpacked is not null);
            Assert.Contains("единственная", main.Unpacked!.Hint);
            main.AnswerUnpackedCommand.Execute(null);
            Pump();
            Assert.Single(main.Sidebar.Rows);
        });
    }

    [Fact]
    public Task Spoilers_stay_hidden_in_the_list_and_in_favorites() => Run(Chat("private_group",
        Text(1, new object[] { new { type = "plain", text = "убийца - " }, new { type = "spoiler", text = "дворецкий" } }),
        new Dictionary<string, object> { ["id"] = 2, ["type"] = "message", ["date"] = "2026-01-01T09:00:00", ["from"] = "Анна", ["from_id"] = "user1", ["text"] = "", ["photo"] = "photos/p.png", ["width"] = 1, ["height"] = 1, ["media_spoiler"] = true }),
        (w, main) =>
    {
        Assert.Equal("Анна: убийца - •••", main.Sidebar.Rows.Single().Preview);
        Assert.DoesNotContain("дворецкий", File.ReadAllText(main.Library.FilePath));
        var photo = main.Current!.Chat.Messages.OfType<Core.Model.MediaMessage>().Single();
        _ = main.ToggleFavoriteAsync(main.Current, photo);
        Wait(() => main.Library.Current.Favorites.Count == 1);
        main.IsFavoritesOpen = true;
        Pump();
        var card = main.Favorites.Cards.Single();
        Assert.True(card.IsBlurred);
        main.Favorites.RevealCommand.Execute(card);
        Assert.False(card.IsBlurred);
    });

    [Fact]
    public Task Long_press_opens_the_menu_and_not_the_chat() => Run(Chat("private_group", Text(1, "раз")), (w, main) =>
    {
        main.Change(l => l.AddFolder("Учёба", 0));
        Pump();
        var row = w.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is SideRow { IsFolder: true } && b.Classes.Contains("row"));
        var at = row.TranslatePoint(new Point(100, 20), w)!.Value;
        var finger = new Pointer(Pointer.GetNextFreeId(), PointerType.Touch, true);
        var down = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        var up = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
        void Touch(bool hold)
        {
            row.RaiseEvent(new PointerPressedEventArgs(row, finger, w, at, 0, down, KeyModifiers.None));
            if (hold) row.RaiseEvent(new ContextRequestedEventArgs());
            ((Avalonia.Interactivity.Interactive)(finger.Captured ?? row)).RaiseEvent(new PointerReleasedEventArgs(row, finger, w, at, 0, up, KeyModifiers.None, MouseButton.Left));
            finger.Capture(null);
            Pump();
        }
        bool Expanded() => main.Library.Current.Nodes.Single(n => n.IsFolder).Expanded;
        Touch(hold: true);
        Assert.True(row.ContextMenu!.IsOpen);
        Assert.True(Expanded());                // папка не свернулась: сработало только меню
        row.ContextMenu.Close();
        Pump();
        Touch(hold: false);
        Assert.False(Expanded());               // обычное нажатие работает
    });

    [Fact]
    public Task Favorites_keep_the_place_when_something_changes_above() => Run(Chat("private_group", Enumerable.Range(1, 30).Select(i => Text(i,
        i == 20 ? new object[] { new { type = "spoiler", text = "дворецкий" } } : $"№{i} " + string.Join(" ", Enumerable.Repeat("слово", i % 5 * 15)))).ToArray()), (w, main) =>
    {
        var t = main.AddFavoritesAsync(main.Current!, main.Current!.Chat.Messages);
        Wait(() => t.IsCompleted);
        main.IsFavoritesOpen = true;
        Pump(20);
        var scroll = w.GetVisualDescendants().OfType<FavoritesView>().Single().FindControl<ScrollViewer>("Scroll")!;
        RichText Of(int index) => w.GetVisualDescendants().OfType<RichText>().Single(r => r.DataContext == main.Favorites.Cards[index]);
        double Y(RichText r) => r.TranslatePoint(default, scroll)!.Value.Y;
        // поворот телефона, пока список внизу: окно выше и уже, а последнее всё равно на виду
        (w.Width, w.Height) = (900, 560);
        Pump(20);
        (w.Width, w.Height) = (560, 900);
        Pump(20);
        Assert.InRange(scroll.Offset.Y, scroll.Extent.Height - scroll.Viewport.Height - 2, scroll.Extent.Height);
        // открыли спойлер посередине списка
        scroll.Offset = scroll.Offset.WithY(scroll.Offset.Y + Y(Of(19)) - 200);
        Pump(20);
        var spoiler = Of(19);
        var at = At(spoiler, 3, w);
        w.MouseDown(at, MouseButton.Left); w.MouseUp(at, MouseButton.Left);
        Pump();
        Assert.Equal("дворецкий", spoiler.VisibleText);
        var y = Y(spoiler);
        // убрали и вернули карточку далеко выше экрана, потом ниже
        foreach (var index in new[] { 2, 27 })
        {
            main.Favorites.RemoveCommand.Execute(main.Favorites.Cards[index]);
            Pump(20);
            Assert.Equal(29, main.Favorites.Shown.Count);
            Assert.InRange(Y(spoiler), y - 1, y + 1);
            main.RunToastCommand.Execute(null);
            Pump(20);
            Assert.Equal(30, main.Favorites.Shown.Count);
            Assert.InRange(Y(spoiler), y - 1, y + 1);
        }
        Assert.Same(spoiler, Of(19));
        Assert.Equal("дворецкий", spoiler.VisibleText);
    });

    [Fact]
    public Task Many_favorites_are_added_in_portions_without_jumps() => Run(Chat("private_group", Enumerable.Range(1, 150).Select(i => (object)new Dictionary<string, object>
    {
        ["id"] = i, ["type"] = "message", ["date"] = new DateTime(2026, 1, 1).AddMinutes(i).ToString("s"), ["from"] = "Анна", ["from_id"] = "user1",
        ["text"] = $"№{i} " + string.Join(" ", Enumerable.Repeat("слово", i % 7 * 12)),
    }).ToArray()), (w, main) =>
    {
        var t = main.AddFavoritesAsync(main.Current!, main.Current!.Chat.Messages);
        Wait(() => t.IsCompleted);
        main.IsFavoritesOpen = true;
        Pump(20);
        Assert.Equal(150, main.Favorites.Cards.Count);
        Assert.Equal(40, main.Favorites.Shown.Count);
        var scroll = w.GetVisualDescendants().OfType<FavoritesView>().Single().FindControl<ScrollViewer>("Scroll")!;
        // верхняя видимая карточка и её место
        (int Index, double Y) Top() => w.GetVisualDescendants().OfType<RichText>().Where(r => r.DataContext is FavoriteCard && r.IsEffectivelyVisible)
            .Select(r => (main.Favorites.Cards.ToList().IndexOf((FavoriteCard)r.DataContext!), r.TranslatePoint(default, scroll)!.Value.Y)).Where(x => x.Y > 0).MinBy(x => x.Y);
        scroll.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.LeftShift });
        var last = Top();
        for (var step = 0; step < 400 && last.Index > 0; step++)
        {
            scroll.Offset = scroll.Offset.WithY(Math.Max(0, scroll.Offset.Y - 100));
            Pump(6);
            var now = Top();
            Assert.InRange(last.Index - now.Index, 0, 2);      // ни одна карточка не проскочила
            if (now.Index == last.Index) Assert.InRange(now.Y - last.Y, 0, 101);
            last = now;
        }
        Assert.Equal(0, last.Index);
        Assert.Equal(150, main.Favorites.Shown.Count);
    });

    [Fact]
    public Task Favorites_open_at_the_newest_and_can_be_turned_over() => Run(Chat("private_group", Enumerable.Range(1, 30).Select(i => Text(i, i % 3 == 0 ? string.Join(" ", Enumerable.Repeat("длинное сообщение", 40)) + " №" + i : "№" + i)).ToArray()), (w, main) =>
    {
        var chat = main.Current!;
        // добавляем не по порядку сообщений: важно, когда добавили, а не когда написано
        foreach (var i in Enumerable.Range(1, 30).Reverse()) { var t = main.AddFavoritesAsync(chat, [chat.Chat.FindById(i)!]); Wait(() => t.IsCompleted); }
        main.IsFavoritesOpen = true;
        Pump(30);
        var scroll = w.GetVisualDescendants().OfType<FavoritesView>().Single().FindControl<ScrollViewer>("Scroll")!;
        bool Shown(string text) => w.GetVisualDescendants().OfType<RichText>().Any(r => r.ShownText.EndsWith(text) && r.TranslatePoint(new Point(0, r.Bounds.Height - 2), scroll) is { } p && p.Y > 0 && p.Y < scroll.Viewport.Height);
        Assert.EndsWith("№1", main.Favorites.Cards[^1].Item.Plain);
        Assert.True(Shown("№1"));
        Assert.InRange(scroll.Offset.Y, scroll.Extent.Height - scroll.Viewport.Height - 2, scroll.Extent.Height);
        // нажатие без прокрутки - ещё не листание: окно стало ниже, а низ остался на виду
        scroll.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.LeftShift });
        w.Height -= 150;
        Pump(20);
        Assert.True(Shown("№1"));
        w.Height += 150;
        Pump(20);
        // долистали до середины и убрали карточку ниже экрана: видимые остались на тех же местах
        scroll.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.PageUp });
        scroll.Offset = new Vector(0, scroll.Extent.Height / 3);
        Pump(20);
        Dictionary<string, double> Places() => w.GetVisualDescendants().OfType<RichText>().Where(r => r.DataContext is FavoriteCard && r.IsEffectivelyVisible)
            .Select(r => (r.ShownText, Y: r.TranslatePoint(default, scroll)!.Value.Y)).Where(x => x.Y > 0 && x.Y < scroll.Viewport.Height).ToDictionary(x => x.ShownText, x => x.Y);
        var before = Places();
        Assert.NotEmpty(before);
        Assert.DoesNotContain(before.Keys, k => k.EndsWith("№5"));
        main.Favorites.RemoveCommand.Execute(main.Favorites.Cards[25]);
        Pump(20);
        Assert.Equal(before, Places());
        main.RunToastCommand.Execute(null);
        Pump(20);
        Assert.Equal(before, Places());
        Assert.EndsWith("№5", main.Favorites.Cards[25].Item.Plain);
        Assert.Equal(30, main.Favorites.Cards.Count);
        // человек листает сам - вниз не тянем
        main.SettingsPage.FavoritesOrderIndex = 1;
        Pump(30);
        Assert.EndsWith("№30", main.Favorites.Cards[^1].Item.Plain);
        Assert.True(Shown("№30"));
        scroll.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Home });
        scroll.Offset = default;
        Pump(20);
        Assert.InRange(scroll.Offset.Y, 0, 2);
        // номер записи повторился (файл правили руками) - это не повод падать
        main.Change(l => l.Favorites[3] = l.Favorites[3] with { Id = l.Favorites[4].Id });
        main.Change(_ => { });
        Assert.Equal(30, main.Favorites.Cards.Count);
        main.Favorites.Query = "№7";
        Pump();
        Assert.Single(main.Favorites.Cards);
    });

    [Fact]
    public Task Collapsed_list_shows_which_chats_are_in_a_folder() => Run(Chat("private_group", Text(1, "раз")), (_, main) =>
    {
        main.Change(l =>
        {
            ChatEntry E(string n) => new() { Key = n, Name = n, Paths = ["/x/" + n] };
            var outer = l.AddFolder("Учёба", 3);
            var inner = l.AddFolder("Вуз", 4, outer.Id);
            l.Move(l.AddChat(E("а")).Id, inner.Id, DropPlace.Into);
            l.Move(l.AddChat(E("б")).Id, outer.Id, DropPlace.Into);
            l.AddFolder("Пустая", 2);
        });
        // цвет полосы, "(" - начинается этой строкой, ")" - кончается ею
        string Bands() => string.Join(" ", main.Sidebar.Rows.Select(r => r.Name + ":" + string.Join(",", r.Bands.Select(b => (b.Starts ? "(" : "") + b.Color + (b.Ends ? ")" : "")))));
        Assert.Equal("Пустая: Учёба:(3 Вуз:3,(4 а:3,4) б:3) Чат:", Bands());
        Assert.Equal("Учёба / Вуз / а", main.Sidebar.Rows.Single(r => r.Name == "а").FullName);
        main.Sidebar.OpenCommand.Execute(main.Sidebar.Rows.Single(r => r.Name == "Вуз"));
        Assert.Equal("Пустая: Учёба:(3 Вуз:3 б:3) Чат:", Bands());                // закрытая папка своей полосы не имеет
    });

    [Fact]
    public Task Board_has_no_empty_column_and_charts_fill_their_cards() => Run(Chat("public_channel", Enumerable.Range(1, 40).Select(i => Text(i, "пост")).ToArray()), (w, main) =>
    {
        main.Current!.ToggleStatsCommand.Execute(null);
        Wait(() => main.Current.Stats?.Stats is not null);
        Pump(20);
        foreach (var bars in w.GetVisualDescendants().OfType<Bars>().Where(b => b.IsEffectivelyVisible))
        {
            var card = bars.FindAncestorOfType<Border>()!;
            // под столбиками только подписи оси
            Assert.InRange(card.Bounds.Height - bars.TranslatePoint(new Point(0, bars.Bounds.Height), card)!.Value.Y, 20, 60);
        }
        var board = w.GetVisualDescendants().OfType<Board>().Single();
        Assert.True(board.Bounds.Width > 760);     // две колонки
        foreach (var row in board.Children.Where(c => c.IsVisible && c.Classes.Contains("card")).GroupBy(c => c.Bounds.Y))
            if (row.Count() == 1 && row.Single() is var one && one.Bounds.Width < board.Bounds.Width * 0.9)
                Assert.Contains(board.Children, c => c != one && c.IsVisible && c.Bounds.Y < one.Bounds.Bottom && c.Bounds.Bottom > one.Bounds.Y);
    }, 1280);

    [Fact]
    public Task Removed_empty_folder_returns_to_its_place() => Run(Chat("private_group", Text(1, "раз")), (_, main) =>
    {
        main.Change(l => { var outer = l.AddFolder("Учёба", 0); l.AddFolder("Б", 0, outer.Id); l.AddFolder("А", 0, outer.Id); });
        main.Sidebar.RemoveFolderCommand.Execute(main.Sidebar.Rows.Single(r => r.Name == "Б"));
        Assert.DoesNotContain(main.Sidebar.Rows, r => r.Name == "Б");
        main.RunToastCommand.Execute(null);
        Assert.Equal(["А", "Б"], main.Library.Current.Nodes[0].Children.Select(n => n.Folder));
    });

    [Fact]
    public Task Own_look_is_applied_only_by_done() => Run(Chat("private_group", Text(1, "раз")), (_, main) =>
    {
        var row = main.Sidebar.Rows.Single();
        main.ChangeLookCommand.Execute(row);
        main.Look!.PickIconCommand.Execute(main.Look.IconChoices[3]);
        Assert.Equal("IcCap", main.Look.Face.Look!.Icon);
        main.Look.CancelCommand.Execute(null);
        Assert.Null(main.Sidebar.Rows.Single().Face.Look);
        main.ChangeLookCommand.Execute(row);
        main.Look!.PickColorCommand.Execute(main.Look.ColorChoices[4]);
        main.Look.DoneCommand.Execute(null);
        Assert.Equal(4, main.Sidebar.Rows.Single().Face.Look!.Color);
        Assert.Equal(4, main.Current!.Face!.Look!.Color);                    // и в шапке чата
    });

    [Fact]
    public Task Recent_chats_of_the_previous_version_become_the_list()
    {
        var dir = Chat("private_supergroup", Text(1, "раз"), Text(2, "два"));
        var settings = new SettingsStore(Path.Combine(root, "settings"));
        var s = settings.Load();
        s.Recent = [new RecentChat([dir], "Чат", "Частная группа", DateTime.Now, 1, 5), new RecentChat(["/нет"], "Канал", "Публичный канал", DateTime.Now.AddDays(-1), null, 6)];
        settings.Save(s);
        return Run(dir, (_, main) =>
        {
            Assert.Equal("Чат Канал", Names(main));                          // порядок прежний, открытый чат не задвоился
            Assert.Equal(["group:5", "channel:6"], main.Library.Current.Chats.Select(c => c.Key));
        });
    }
}
