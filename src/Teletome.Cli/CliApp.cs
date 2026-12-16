using System.CommandLine;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Cli;

/* Командная строка teletome: та же библиотека Teletome.Core, что у окна и телефона. Коды возврата — для скриптов:
   0 — успех; 1 — прочие ошибки; 2 — ничего не найдено (search, day, show); 3 — экспорт не открылся; 130 — прервано.
   Отдельным классом, а не в Program.cs, — чтобы тесты проверяли вывод и коды без запуска процесса */
public static partial class CliApp
{
    public const int Ok = 0, Failed = 1, NotFound = 2, BadExport = 3, Interrupted = 130;

    public static int Run(string[] args, TextWriter? output = null, TextWriter? error = null, Func<IReadOnlyList<string>, bool>? openWindow = null) =>
        RunAsync(args, output, error, openWindow).GetAwaiter().GetResult();

    public static async Task<int> RunAsync(string[] args, TextWriter? output = null, TextWriter? error = null, Func<IReadOnlyList<string>, bool>? openWindow = null)
    {
        // Чужие названия и тексты не должны управлять терминалом (OSC 52 — подмена буфера обмена и т. п.)
        var o = new SafeWriter(output ?? Console.Out, terminal: output is null && !Console.IsOutputRedirected);
        var e = new SafeWriter(error ?? Console.Error);
        var launch = openWindow ?? LaunchWindow;
        // Выделение найденного — служебными символами (не ESC): SafeWriter превращает их в инверсию только в терминале
        if (output is null && !Console.IsOutputRedirected) Format.Highlight = (SafeWriter.MarkOn, SafeWriter.MarkOff);

        var json = new Option<bool>("--json") { Description = "Вывод в JSON — для скриптов", Recursive = true };
        Argument<string> PathArg() => new("путь") { Description = "Папка экспорта Telegram Desktop, папка с ней, result.json, архив .zip или .7z" };

        var openPath = new Argument<string?>("путь") { Description = "Открыть экспорт в окне Teletome", Arity = ArgumentArity.ZeroOrOne };
        var root = new RootCommand($"Teletome — навигатор по экспортированным чатам Telegram. Версия {Version}.\n" +
                                   "Без команды и с путём — открыть экспорт в окне.") { openPath };
        root.Options.Add(json);
        var add = new Option<string[]>("--add") { Description = "Ещё один экспорт того же чата (можно повторять): склеиваются в один чат", Recursive = true, AllowMultipleArgumentsPerToken = false };
        root.Options.Add(add);
        string[] Paths(ParseResult p, string first) => [first, .. p.GetValue(add) ?? []];

        var infoPath = PathArg();
        var info = new Command("info", "Кратко о чате: название, вид, период, участники, медиа") { infoPath };

        var statsPath = PathArg();
        var statsCsv = new Option<bool>("--csv") { Description = "Выгрузка в CSV (раздел, ключ, значение) — в таблицу" };
        var statsOut = new Option<string?>("--out") { Description = "Файл для --csv и --json (по умолчанию — в вывод)" };
        var sf = new Filters();
        var stats = new Command("stats", "Статистика: сводка, участники, когда пишут, ответы, реакции, слова, сайты; --from — по одному участнику") { statsPath, statsCsv, statsOut };
        sf.AddPeriodTo(stats);

        var searchPath = PathArg();
        var searchText = new Argument<string>("текст") { Description = "Что искать (пустая строка \"\" — все сообщения по фильтрам)" };
        var f = new Filters();
        var limit = new Option<int>("--limit") { Description = "Сколько совпадений показать (0 — все)", DefaultValueFactory = _ => 50 };
        var search = new Command("search", "Поиск по тексту, подписи к файлам и опросам — с фильтрами") { searchPath, searchText, limit };
        f.AddTo(search);

        var dayPath = PathArg();
        var dayArg = new Argument<string>("дата") { Description = "День: 2025-02-18, 18.02.2025 или месяц 2025-02" };
        var day = new Command("day", "Сообщения за день (или первый день месяца с сообщениями) — «перейти к дате»") { dayPath, dayArg };

        var showPath = PathArg();
        var showId = new Argument<int>("номер") { Description = "Номер сообщения (id в экспорте)" };
        var context = new Option<int>("--context") { Description = "Сколько сообщений показать до и после", DefaultValueFactory = _ => 0 };
        var show = new Command("show", "Одно сообщение подробно (с ответом, реакциями, файлом)") { showPath, showId, context };

        var mediaPath = PathArg();
        var section = new Argument<string>("раздел") { Description = "photos, videos, files, voice, audio, links, polls" };
        section.AcceptOnlyFromAmong("photos", "videos", "files", "voice", "audio", "links", "polls");
        var media = new Command("media", "«Общие медиа»: фото, видео, файлы, голосовые, аудио, ссылки, опросы") { mediaPath, section };

        var membersPath = PathArg();
        var members = new Command("members", "Участники: число сообщений, первое и последнее") { membersPath };

        var exportPath = PathArg();
        var format = new Option<string>("--format") { Description = "csv, md или json", DefaultValueFactory = _ => "csv" };
        format.AcceptOnlyFromAmong("csv", "md", "json");
        var outFile = new Option<string?>("--out") { Description = "Файл (по умолчанию — в вывод)" };
        var ef = new Filters();
        var export = new Command("export", "Выгрузка сообщений в CSV, Markdown или JSON (с теми же фильтрами, что у поиска)") { exportPath, format, outFile };
        ef.AddTo(export);

        var sourcesPath = PathArg();
        var sources = new Command("sources", "Экспорты, из которых склеен чат: периоды, перекрытия, пропуски, итоги склейки (--add — ещё экспорты)") { sourcesPath };

        foreach (var c in new[] { sources, info, stats, search, day, show, media, members, export }) root.Subcommands.Add(c);

        root.SetAction(p =>
        {
            if (p.GetValue(openPath) is not { } path) { o.WriteLine(root.Description); o.WriteLine("Команды — teletome --help."); return Ok; }
            // Все выгрузки — основная и --add: окно склеит их в один чат
            var all = Paths(p, path).Select(System.IO.Path.GetFullPath).ToList();
            if (all.FirstOrDefault(x => !File.Exists(x) && !Directory.Exists(x)) is { } missing) { e.WriteLine($"Нет такой папки или файла: {missing}"); return BadExport; }
            if (launch(all)) return Ok;
            e.WriteLine("Окно Teletome не найдено: установите приложение или запустите его и откройте папку там.");
            return Failed;
        });

        info.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(infoPath)!), e, ct, chat =>
        {
            if (p.GetValue(json)) Json(o, Format.InfoJson(chat)); else Format.Info(o, chat);
            return Ok;
        }));

        stats.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(statsPath)!), e, ct, chat =>
        {
            if (sf.Stats(p, chat, e) is not { } q) return Failed;
            var s = ChatStats.Of(chat, q);
            var file = p.GetValue(statsOut);
            var asCsv = p.GetValue(statsCsv);
            var asJson = p.GetValue(json);
            if (asCsv && asJson) { e.WriteLine("--csv и --json вместе не работают: выберите одно."); return Failed; }
            if (file is not null && !asCsv && !asJson) { e.WriteLine("--out нужен вместе с --csv или --json."); return Failed; }
            using var w = file is null ? null : new StreamWriter(file, false, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: asCsv));
            // Выгрузка — данные, а не текст для глаз: в файл или перенаправленный вывод пишется как есть
            var target = (TextWriter?)w ?? o.Data;
            if (asCsv) StatsExporter.Csv(target, s);
            else if (asJson) StatsExporter.Json(target, s);
            else { Format.Stats(o, chat, s); return Ok; }
            if (file is not null) e.WriteLine($"Статистика выгружена → {file}");
            return Ok;
        }));

        sources.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(sourcesPath)!), e, ct, chat =>
        {
            if (p.GetValue(json)) Json(o, Format.SourcesJson(chat)); else Format.Sources(o, chat);
            return Ok;
        }));

        search.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(searchPath)!), e, ct, chat =>
        {
            if (f.Query(p, chat, p.GetValue(searchText) ?? "", e) is not { } q) return Failed;
            IReadOnlyList<SearchHit> hits;
            try { hits = ChatSearch.Run(chat, q, ct); }
            catch (SearchException x) { e.WriteLine(x.Message); return Failed; }
            var max = p.GetValue(limit);
            var shown = max > 0 ? hits.Take(max).ToList() : hits;
            if (p.GetValue(json)) Json(o, new { total = hits.Count, hits = shown.Select(h => Format.MessageJson(h.Message, h.Ranges)) });
            else Format.Hits(o, hits.Count, shown);
            return hits.Count > 0 ? Ok : NotFound;
        }));

        day.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(dayPath)!), e, ct, chat =>
        {
            if (ParseDay(p.GetValue(dayArg)!) is not { } d) { e.WriteLine("Не понял дату: нужна 2025-02-18, 18.02.2025 или 2025-02."); return Failed; }
            if (chat.Index.FirstOnOrAfter(d.Day) is not { } first) { e.WriteLine("В чате нет сообщений."); return NotFound; }
            var list = chat.Messages.Skip(first.Index).TakeWhile(m => m.Day == first.Day).ToList();
            if (p.GetValue(json)) Json(o, new { requested = d.Day, day = first.Day, messages = list.Select(m => Format.MessageJson(m)) });
            else
            {
                if (first.Day != d.Day) o.WriteLine($"{(d.IsMonth ? "Первый день месяца" : "Ближайший день")} с сообщениями — {Format.LongDay(first.Day)}.");
                Format.Day(o, first.Day, list);
            }
            return Ok;
        }));

        show.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(showPath)!), e, ct, chat =>
        {
            if (chat.FindById(p.GetValue(showId)) is not { } m) { e.WriteLine($"Сообщения №{p.GetValue(showId)} в чате нет."); return NotFound; }
            var around = Math.Max(0, p.GetValue(context));
            var from = Math.Max(0, m.Index - around);
            var list = chat.Messages.Skip(from).Take(m.Index - from + around + 1).ToList();
            if (p.GetValue(json)) Json(o, new { message = Format.MessageJson(m), context = list.Where(x => x != m).Select(x => Format.MessageJson(x)) });
            else Format.Show(o, chat, m, list);
            return Ok;
        }));

        media.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(mediaPath)!), e, ct, chat =>
        {
            var s = Enum.Parse<MediaSection>(p.GetValue(section)!, ignoreCase: true);
            if (p.GetValue(json))
            {
                if (s == MediaSection.Links) Json(o, chat.Index.Links.Select(l => new { id = l.Message.Id, date = l.Message.Date, url = l.Url, text = l.Text }));
                else Json(o, chat.Index.Media(s).Select(m => Format.MessageJson(m)));
            }
            else Format.Media(o, chat, s);
            return Ok;
        }));

        members.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(membersPath)!), e, ct, chat =>
        {
            if (p.GetValue(json))
                Json(o, chat.Participants.Select(x => new { id = x.Id, name = x.Name, messages = x.MessageCount, first = x.First, last = x.Last }));
            else Format.Members(o, chat);
            return Ok;
        }));

        export.SetAction((p, ct) => WithChat(Paths(p, p.GetValue(exportPath)!), e, ct, chat =>
        {
            if (ef.Query(p, chat, "", e) is not { } q) return Failed;
            var list = q.IsEmpty ? chat.Messages : ChatSearch.Run(chat, q, ct).Select(h => h.Message).ToList();
            var file = p.GetValue(outFile);
            using var w = file is null ? null : new StreamWriter(file, false, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: p.GetValue(format) == "csv"));
            // Выгрузка — данные: в файл или перенаправленный вывод как есть, в терминал — через фильтр
            var target = (TextWriter?)w ?? o.Data;
            switch (p.GetValue(format))
            {
                case "md": Exporter.Markdown(target, chat, list, file is null ? null : Path.GetDirectoryName(Path.GetFullPath(file))); break;
                case "json": Exporter.Json(target, chat, list); break;
                default: Exporter.Csv(target, list); break;
            }
            if (file is not null) e.WriteLine($"Выгружено сообщений: {list.Count} → {file}");
            return Ok;
        }));

        var config = new InvocationConfiguration { Output = o, Error = e };
        try { return await root.Parse(args).InvokeAsync(config); }
        catch (OperationCanceledException) { e.WriteLine("Прервано."); return Interrupted; }
    }

    public static string Version =>
        typeof(CliApp).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "?";

    /* Открыть чат, выполнить команду, закрыть. Ошибки экспорта — понятной строкой и кодом 3 */
    static async Task<int> WithChat(IEnumerable<string> paths, TextWriter e, CancellationToken ct, Func<Chat, int> body)
    {
        Chat chat;
        var loader = new ChatLoader();
        string? unpacking = null;
        loader.Unpacking += (_, u) =>
        {
            if (unpacking == u.Archive) return;
            unpacking = u.Archive;
            e.WriteLine($"Распаковываю «{u.Archive}» ({Format.Size(u.Total)}), это один раз…");
        };
        try { chat = await loader.LoadManyFromAsync(paths, ct); }
        catch (ExportException x) { e.WriteLine(x.Message); return BadExport; }
        catch (IOException x) { e.WriteLine($"Не удалось прочитать экспорт: {x.Message}"); return BadExport; }
        catch (UnauthorizedAccessException x) { e.WriteLine($"Нет доступа: {x.Message}"); return BadExport; }
        using (chat)
        {
            try { return body(chat); }
            catch (IOException x) { e.WriteLine($"Ошибка записи: {x.Message}"); return Failed; }
            catch (UnauthorizedAccessException x) { e.WriteLine($"Нет доступа: {x.Message}"); return Failed; }
        }
    }

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    internal static void Json(TextWriter o, object value) => o.WriteLine(JsonSerializer.Serialize(value, JsonOptions));

    internal static string ToJson(object value) => JsonSerializer.Serialize(value, JsonOptions);

    /* День: 2025-02-18, 18.02.2025; месяц: 2025-02 или 02.2025 — первое число */
    internal static (DateOnly Day, bool IsMonth)? ParseDay(string s)
    {
        s = s.Trim();
        string[] days = ["yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy"];
        if (DateOnly.TryParseExact(s, days, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return (d, false);
        if (DateOnly.TryParseExact(s, ["yyyy-MM", "MM.yyyy", "M.yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return (d, true);
        return null;
    }

    /* Окно — Teletome.Desktop рядом с командой (так ставят .deb и установщик) или в PATH */
    static bool LaunchWindow(IReadOnlyList<string> paths)
    {
        var exe = OperatingSystem.IsWindows() ? "Teletome.Desktop.exe" : "Teletome.Desktop";
        var near = System.IO.Path.Combine(AppContext.BaseDirectory, exe);
        var candidates = new[] { near }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(System.IO.Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Select(d => System.IO.Path.Combine(d, exe)));
        if (candidates.FirstOrDefault(File.Exists) is not { } found) return false;
        var psi = new ProcessStartInfo(found) { UseShellExecute = false };
        foreach (var path in paths) psi.ArgumentList.Add(path);
        // Linux: своя HarfBuzz приложения - раньше системной, иначе при первом построении кэша шрифтов вызовы смешиваются
        // и окно падает (free(): invalid pointer в hb_font_create); то же делает /usr/bin/teletome-app из пакета
        var hb = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(found)!, "libHarfBuzzSharp.so");
        if (OperatingSystem.IsLinux() && File.Exists(hb))
            psi.Environment["LD_PRELOAD"] = Environment.GetEnvironmentVariable("LD_PRELOAD") is { Length: > 0 } pre ? hb + ":" + pre : hb;
        Process.Start(psi);
        return true;
    }

    /* Фильтры поиска и выгрузки: автор, период, виды сообщений, регулярное выражение, регистр */
    sealed class Filters
    {
        readonly Option<string?> from = new("--from") { Description = "Автор: имя (часть имени) или идентификатор участника" };
        readonly Option<string?> since = new("--since") { Description = "С этого дня включительно: 2025-02-18 или 18.02.2025" };
        readonly Option<string?> until = new("--until") { Description = "По этот день включительно" };
        readonly Option<string[]> type = new("--type") { Description = "Вид: text, photo, video, videonote, voice, audio, file, sticker, animation, poll, contact, location, service (можно несколько)", AllowMultipleArgumentsPerToken = true };
        readonly Option<bool> links = new("--links") { Description = "Только сообщения со ссылками" };
        readonly Option<bool> regex = new("--regex") { Description = "Текст — регулярное выражение .NET" };
        readonly Option<bool> matchCase = new("--case") { Description = "Учитывать регистр" };

        public void AddTo(Command c)
        {
            foreach (var x in new Option[] { from, since, until, type, links, regex, matchCase }) c.Options.Add(x);
        }

        public void AddPeriodTo(Command c)
        {
            foreach (var x in new Option[] { from, since, until }) c.Options.Add(x);
        }

        /* Для статистики: участник (--from) и период */
        public StatsQuery? Stats(ParseResult p, Chat chat, TextWriter e)
        {
            if (!TryAuthor(p, chat, e, out var author)) return null;
            try { return new StatsQuery { ParticipantId = author, Since = DayOption(p, since), Until = DayOption(p, until) }; }
            catch (ArgumentException x) { e.WriteLine(x.Message); return null; }
        }

        bool TryAuthor(ParseResult p, Chat chat, TextWriter e, out string? author)
        {
            author = null;
            if (p.GetValue(from) is not { } who) return true;
            var found = chat.Participants.Where(x => x.Id == who || x.Name.Contains(who, StringComparison.CurrentCultureIgnoreCase)).ToList();
            if (found.Count != 1)
            {
                e.WriteLine(found.Count == 0 ? $"Участника «{who}» нет. Список — teletome members."
                    : $"«{who}» подходит нескольким участникам: {string.Join(", ", found.Select(x => $"{x.Name} ({x.Id})"))}");
                return false;
            }
            author = found[0].Id;
            return true;
        }

        static DateOnly? DayOption(ParseResult p, Option<string?> opt)
        {
            if (p.GetValue(opt) is not { } s) return null;
            return ParseDay(s) is { IsMonth: false } d ? d.Day : throw new ArgumentException($"Не понял дату «{s}»: нужна 2025-02-18 или 18.02.2025");
        }

        public SearchQuery? Query(ParseResult p, Chat chat, string text, TextWriter e)
        {
            string? author = null;
            if (p.GetValue(from) is { } who)
            {
                var found = chat.Participants.Where(x => x.Id == who || x.Name.Contains(who, StringComparison.CurrentCultureIgnoreCase)).ToList();
                if (found.Count != 1)
                {
                    e.WriteLine(found.Count == 0 ? $"Участника «{who}» нет. Список — teletome members."
                        : $"«{who}» подходит нескольким участникам: {string.Join(", ", found.Select(x => $"{x.Name} ({x.Id})"))}");
                    return null;
                }
                author = found[0].Id;
            }
            DateOnly? Day(Option<string?> opt)
            {
                if (p.GetValue(opt) is not { } s) return null;
                return ParseDay(s) is { IsMonth: false } d ? d.Day : throw new ArgumentException($"Не понял дату «{s}»: нужна 2025-02-18 или 18.02.2025");
            }
            var kinds = new HashSet<MessageKind>();
            foreach (var t in p.GetValue(type) ?? [])
            {
                if (!Enum.TryParse<MessageKind>(t, ignoreCase: true, out var k)) { e.WriteLine($"Неизвестный вид «{t}». Есть: {string.Join(", ", Enum.GetNames<MessageKind>().Select(n => n.ToLowerInvariant()))}"); return null; }
                kinds.Add(k);
            }
            try
            {
                return new SearchQuery
                {
                    Text = text, Regex = p.GetValue(regex), MatchCase = p.GetValue(matchCase), AuthorId = author,
                    Since = Day(since), Until = Day(until), Kinds = kinds, WithLinks = p.GetValue(links),
                };
            }
            catch (ArgumentException x) { e.WriteLine(x.Message); return null; }
        }
    }
}

/* Вывод в терминал без управляющих символов из данных выгрузки: ESC, прочие C0 (кроме перевода строки и табуляции) и C1
   заменяются на «�». Выделение найденного ставится служебными символами MarkOn/MarkOff (из области частного
   использования Юникода) и только здесь превращается в инверсию; такие же символы в данных тоже заменяются на «�» —
   подделать оформление данными нельзя */
sealed class SafeWriter(TextWriter inner, bool terminal = false) : TextWriter
{
    public const string MarkOn = "\uE000", MarkOff = "\uE001";
    /* Куда писать выгрузку (CSV, JSON, Markdown): в терминал — с фильтром, в файл или конвейер — без искажений */
    public TextWriter Data => terminal ? this : inner;
    public override System.Text.Encoding Encoding => inner.Encoding;
    public override IFormatProvider FormatProvider => inner.FormatProvider;
    [System.Diagnostics.CodeAnalysis.AllowNull] public override string NewLine { get => inner.NewLine; set => inner.NewLine = value; }

    static bool Plain(char c) => c is '\n' or '\r' or '\t' || (c >= ' ' && (c < '\u007f' || c > '\u009f') && c is not ('\uE000' or '\uE001'));

    public override void Write(char value) => inner.Write(Plain(value) ? value : '\uFFFD');

    public override void Write(string? value)
    {
        if (value is null) return;
        var sb = new System.Text.StringBuilder(value.Length);
        foreach (var c in value)
            sb.Append(c == '\uE000' && Marks ? "\e[7m" : c == '\uE001' && Marks ? "\e[27m" : Plain(c) ? c.ToString() : "\uFFFD");
        inner.Write(sb.ToString());
    }

    /* Маркеры выделения пропускаются как инверсия только тогда, когда их поставила сама команда (Format.Highlight) */
    public static bool Marks => Format.Highlight.Open == MarkOn;

    public override void WriteLine(string? value) { Write(value); inner.WriteLine(); }
    public override void Flush() => inner.Flush();
}
