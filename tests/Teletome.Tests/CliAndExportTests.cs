using Teletome.Cli;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Tests;

public sealed class CliAndExportTests
{
    static string Data(string name) => Path.Combine(AppContext.BaseDirectory, "Data", name);

    static (int Code, string Out, string Err) Run(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = CliApp.Run(args, o, e, openWindow: _ => true);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public void Info_shows_chat_summary()
    {
        var (code, output, _) = Run("info", Data("group"));
        Assert.Equal(CliApp.Ok, code);
        Assert.Contains("Курсовой проект · защита — частная группа", output);
        Assert.Contains("не выгружено 1 файл ", output);
    }

    [Fact]
    public void Missing_export_is_code_3_with_a_reason()
    {
        var (code, _, err) = Run("info", "/нет/такой/папки");
        Assert.Equal(CliApp.BadExport, code);
        Assert.Contains("Нет такой папки", err);
    }

    [Fact]
    public void Search_finds_with_filters_and_reports_nothing_found_with_code_2()
    {
        var (code, output, _) = Run("search", Data("group"), "пятниц");
        Assert.Equal(CliApp.Ok, code);
        Assert.Contains("⟦", output);
        var anna = Run("search", Data("group"), "", "--from", "Анна", "--limit", "0");
        Assert.Equal(CliApp.Ok, anna.Code);
        var expected = System.Text.Json.JsonDocument.Parse(Run("members", Data("group"), "--json").Out).RootElement.EnumerateArray()
            .First(x => x.GetProperty("name").GetString() == "Анна Ветрова").GetProperty("messages").GetInt32();
        Assert.Contains($"Найдено: {expected}", anna.Out);
        Assert.DoesNotContain("Борис Ким", anna.Out);
        var none = Run("search", Data("group"), "абракадабра");
        Assert.Equal(CliApp.NotFound, none.Code);
        Assert.Contains("Ничего не найдено", none.Out);
        Assert.Equal(CliApp.Failed, Run("search", Data("group"), "x", "--from", "Несуществующий").Code);
        Assert.Equal(CliApp.Failed, Run("search", Data("group"), "x", "--type", "fax").Code);
    }

    [Fact]
    public void Day_accepts_month_and_reports_the_first_day_with_messages()
    {
        var (code, output, _) = Run("day", Data("channel"), "2025-01");
        Assert.Equal(CliApp.Ok, code);
        Assert.Contains("января 2025", output);
        Assert.Equal(CliApp.Failed, Run("day", Data("channel"), "вчера").Code);
    }

    [Fact]
    public void Show_prints_poll_and_missing_message_is_code_2()
    {
        var (code, output, _) = Run("show", Data("channel"), "4");
        Assert.Equal(CliApp.Ok, code);
        Assert.Contains("Что разобрать дальше?", output);
        Assert.Contains("60 %", output);
        Assert.Equal(CliApp.NotFound, Run("show", Data("channel"), "999").Code);
    }

    [Fact]
    public void Json_output_is_valid_json()
    {
        foreach (var args in new[] { new[] { "info", Data("group"), "--json" }, ["stats", Data("group"), "--json"], ["members", Data("group"), "--json"],
                     ["media", Data("group"), "voice", "--json"], ["media", Data("group"), "links", "--json"], ["search", Data("group"), "тест", "--json"] })
        {
            var (code, output, _) = Run(args);
            Assert.Equal(CliApp.Ok, code);
            using var _ = System.Text.Json.JsonDocument.Parse(output);
        }
    }

    [Fact]
    public void Export_to_csv_file_escapes_quotes_and_formulas()
    {
        var file = Path.GetTempFileName();
        try
        {
            var (code, _, err) = Run("export", Data("group"), "--format", "csv", "--out", file, "--type", "text");
            Assert.Equal(CliApp.Ok, code);
            Assert.Contains("Выгружено сообщений", err);
            var lines = File.ReadAllLines(file);
            Assert.StartsWith("id,date,author,kind,text", lines[0].TrimStart('﻿'));
            Assert.True(lines.Length > 100);
        }
        finally { File.Delete(file); }

        var w = new StringWriter();
        Exporter.Csv(w, [new TextMessage { Id = 1, Date = new DateTime(2025, 1, 1) }.With("=HYPERLINK(\"x\")")]);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", w.ToString());
    }

    [Fact]
    public async Task Markdown_keeps_spaces_outside_bold_markers()
    {
        using var chat = await ChatLoader.LoadAsync(Data("channel"), TestContext.Current.CancellationToken);
        var w = new StringWriter();
        Exporter.Markdown(w, chat, chat.Messages);
        var md = w.ToString();
        Assert.Contains("**Привет!**", md);
        Assert.Contains("[в документации](<https://learn.microsoft.com/dotnet/csharp/>)", md);
        Assert.Contains("файл больше предела", md);
    }

    [Fact]
    public void Path_without_command_opens_the_window()
    {
        string? opened = null;
        var code = CliApp.Run([Data("group"), "--add", Data("channel")], new StringWriter(), new StringWriter(), p => { opened = p[0] + "|" + p[1]; return true; });
        Assert.Equal(CliApp.Ok, code);
        Assert.Equal(Path.GetFullPath(Data("group")) + "|" + Path.GetFullPath(Data("channel")), opened);
        Assert.Equal(CliApp.Failed, CliApp.Run([Data("group")], new StringWriter(), new StringWriter(), _ => false));
    }

    [Theory]
    [InlineData("2025-02-18", 2025, 2, 18, false)]
    [InlineData("18.02.2025", 2025, 2, 18, false)]
    [InlineData("2025-02", 2025, 2, 1, true)]
    [InlineData("2.2025", 2025, 2, 1, true)]
    public void Dates_in_several_formats(string s, int y, int m, int d, bool month)
    {
        var r = CliApp.ParseDay(s)!.Value;
        Assert.Equal(new DateOnly(y, m, d), r.Day);
        Assert.Equal(month, r.IsMonth);
    }
}

static class MessageTestExtensions
{
    public static Message With(this Message m, string text)
    {
        typeof(Message).GetProperty(nameof(Message.Text))!.SetValue(m, new FormattedText([new TextSpan(SpanKind.Plain, text)]));
        return m;
    }
}
