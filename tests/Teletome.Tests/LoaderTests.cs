using System.IO.Compression;
using System.Text;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.Tests;

public sealed class LoaderTests
{
    static string Data(string name) => Path.Combine(AppContext.BaseDirectory, "Data", name);
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Group_sample_has_participants_service_messages_and_every_media_kind()
    {
        using var chat = await ChatLoader.LoadAsync(Data("group"), Ct);
        Assert.Equal("Курсовой проект · защита", chat.Name);
        Assert.Equal(ChatKind.PrivateSupergroup, chat.Kind);
        Assert.True(chat.IsGroup);
        Assert.Equal(6, chat.Participants.Count);
        Assert.Equal(7, chat.Messages.Count(m => m.IsService));
        foreach (var k in new[] { MessageKind.Photo, MessageKind.Video, MessageKind.VideoNote, MessageKind.Voice, MessageKind.Audio,
                     MessageKind.File, MessageKind.Sticker, MessageKind.Animation, MessageKind.Poll, MessageKind.Contact, MessageKind.Location })
            Assert.Contains(chat.Messages, m => m.Kind == k);
        Assert.Equal(chat.Messages.Count(m => !m.IsService), chat.Participants.Sum(p => p.MessageCount));
    }

    [Fact]
    public async Task Messages_are_in_time_order_with_indexes_and_resolved_replies()
    {
        using var chat = await ChatLoader.LoadAsync(Data("group"), Ct);
        for (var i = 0; i < chat.Messages.Count; i++) Assert.Equal(i, chat.Messages[i].Index);
        Assert.True(chat.Messages.Zip(chat.Messages.Skip(1)).All(p => p.First.Date <= p.Second.Date));
        var replies = chat.Messages.Where(m => m.ReplyToId is not null).ToList();
        Assert.NotEmpty(replies);
        Assert.All(replies, r => Assert.Equal(r.ReplyToId, r.ReplyTo?.Id));
    }

    [Fact]
    public async Task Channel_sample_keeps_signature_custom_emoji_poll_forward_buttons_and_missing_file()
    {
        using var chat = await ChatLoader.LoadAsync(Data("channel"), Ct);
        Assert.True(chat.IsChannel);
        var hello = chat.FindById(2)!;
        Assert.Equal("Редактор", hello.Signature);
        Assert.Equal(SpanKind.CustomEmoji, hello.Text.Spans[0].Kind);
        Assert.Equal("stickers/sticker.webp", hello.Text.Spans[0].DocumentId);
        Assert.Contains(hello.Reactions, r => r.IsCustom);

        var poll = Assert.IsType<PollMessage>(chat.FindById(4));
        Assert.Equal(10, poll.Poll.TotalVoters);
        Assert.Equal(0.6, poll.Poll.Share(poll.Poll.Answers[0]), 3);

        var video = Assert.IsType<MediaMessage>(chat.FindById(5));
        Assert.True(video.File.IsMissing);
        Assert.Equal("файл больше предела, заданного при экспорте", video.File.MissingReason);

        var fwd = chat.FindById(6)!;
        Assert.Equal("Другой канал", fwd.ForwardedFrom);
        Assert.Equal("https://example.com/open", fwd.Buttons[0][0].Url);
        Assert.Equal("https://learn.microsoft.com/dotnet/csharp/", fwd.Text.Links.Single().Target);

        Assert.Same(poll, chat.FindById(7)!.ReplyTo);
        var service = Assert.IsType<ServiceMessage>(chat.Messages[0]);
        Assert.Equal("Канал «Заметки о C#» создан", service.Description);
    }

    [Fact]
    public async Task Zip_with_export_inside_a_folder_opens_like_the_folder()
    {
        var zip = Path.Combine(Path.GetTempPath(), $"teletome-{Guid.NewGuid():N}.zip");
        try
        {
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (var f in Directory.EnumerateFiles(Data("channel"), "*", SearchOption.AllDirectories))
                    z.CreateEntryFromFile(f, "ChatExport_2026-12-03/" + Path.GetRelativePath(Data("channel"), f).Replace('\\', '/'));
            using var chat = await ChatLoader.LoadAsync(zip, Ct);
            Assert.Equal("Заметки о C#", chat.Name);
            var photo = chat.Messages.OfType<MediaMessage>().First(m => m.Kind == MessageKind.Photo);
            Assert.True(chat.Storage.Exists(photo.File.Path!));
            using var s = chat.Storage.OpenRead(photo.File.Path!);
            Assert.Equal(0xFF, s.ReadByte());   // JPEG
            Assert.Null(chat.Storage.LocalPath(photo.File.Path!));
        }
        finally { File.Delete(zip); }
    }

    [Fact]
    public void Export_folder_is_found_one_or_two_levels_deep_and_ambiguity_is_reported()
    {
        var root = Temp();
        try
        {
            var inner = Directory.CreateDirectory(Path.Combine(root, "Чат", "Telegram - 'Чат' - ChatExport_2026-10-31 (html + json)")).FullName;
            File.WriteAllText(Path.Combine(inner, "result.json"), "{}");
            Assert.Equal(inner, ChatLoader.FindExportFolder(root));
            var other = Directory.CreateDirectory(Path.Combine(root, "Другой")).FullName;
            File.WriteAllText(Path.Combine(other, "result.json"), "{}");
            var e = Assert.Throws<ExportException>(() => ChatLoader.FindExportFolder(root));
            Assert.Contains("несколько экспортов", e.Message);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Folder_without_result_json_explains_what_is_needed()
    {
        var root = Temp();
        try { Assert.Contains("JSON", Assert.Throws<ExportException>(() => ChatLoader.FindExportFolder(root)).Message); }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("""{"name":"x","type":"personal_chat","messages":[{"id":1,"type":"message","date":"2025-01-01T10:00:00","text":"a"}""")]
    [InlineData("""{"name":"x","messages":[{"id":1,"type":"message","date":"2025-01-01T10:00:00","text":"a"},{"id":2""")]
    [InlineData("""[1,2,3]""")]
    [InlineData("""{"name":"x","messages":{}}""")]
    [InlineData("""not json""")]
    public async Task Truncated_or_broken_json_is_an_export_error(string json)
    {
        var root = Write(json);
        try { await Assert.ThrowsAsync<ExportException>(() => ChatLoader.LoadAsync(root, Ct)); }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Old_text_format_bom_unknown_fields_and_messages_without_date_are_handled()
    {
        var json = "﻿" + """
        {"about":"x","name":"Старый","type":"personal_chat","id":5,"future_field":{"a":[1,2]},"messages":[
          {"id":1,"type":"message","date":"2019-05-01T10:00:00","from":"Ира","from_id":"user7","text":"просто строка","new":{"x":1}},
          {"id":2,"type":"message","date":"2019-05-01T10:01:00","from":"Ира","from_id":"user7","text":["см. ",{"type":"link","text":"example.com"}," ок"]},
          {"id":3,"type":"message","from":"Ира","text":"без даты"},
          {"id":4,"type":"message","date_unixtime":"1556704920","from":"Ира","from_id":"user7","text":""}
        ]}
        """;
        var root = Write(json);
        try
        {
            using var chat = await ChatLoader.LoadAsync(root, Ct);
            Assert.Equal(ChatKind.Personal, chat.Kind);
            Assert.Equal(3, chat.Messages.Count);
            Assert.Equal("просто строка", chat.Messages[0].Text.Plain);
            Assert.Equal("https://example.com", chat.Messages[1].Text.Links.Single().Target);
            Assert.Equal("Ира", chat.Participants.Single().Name);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Large_file_is_read_in_pieces_without_losing_messages_across_buffer_boundaries()
    {
        var sb = new StringBuilder("""{"name":"Большой","type":"public_channel","messages":[""");
        const int n = 6000;
        for (var i = 1; i <= n; i++)
        {
            if (i > 1) sb.Append(',');
            sb.Append($$"""{"id":{{i}},"type":"message","date":"2024-01-01T00:00:00","from":"К","from_id":"channel1","text":"{{new string('я', 150 + i % 400)}}","text_entities":[{"type":"plain","text":"{{new string('я', 150 + i % 400)}}"}]}""");
        }
        sb.Append("]}");
        var root = Write(sb.ToString());
        try
        {
            var loader = new ChatLoader();
            var progress = new List<LoadProgress>();
            loader.ProgressChanged += (_, p) => progress.Add(p);
            using var chat = await loader.LoadFromAsync(root, Ct);
            Assert.True(new FileInfo(Path.Combine(root, "result.json")).Length > 3 << 20);
            Assert.Equal(n, chat.Messages.Count);
            Assert.Equal(Enumerable.Range(1, n), chat.Messages.Select(m => m.Id));
            Assert.Equal(1.0, progress[^1].Fraction);
            Assert.True(progress.Count > 3);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Loading_can_be_cancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ChatLoader.LoadAsync(Data("group"), cts.Token));
    }

    [Theory]
    [InlineData("../result.json")]
    [InlineData("photos/../../outside.txt")]
    [InlineData("/etc/passwd")]
    public void Paths_from_the_export_cannot_leave_the_export_folder(string path)
    {
        var root = Temp();
        try
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(root)!, "outside.txt"), "секрет");
            using var storage = new FolderStorage(root);
            Assert.False(storage.Exists(path));
            Assert.Null(storage.LocalPath(path));
            Assert.Throws<FileNotFoundException>(() => storage.OpenRead(path));
        }
        finally { Directory.Delete(root, true); }
    }

    static string Temp() => Directory.CreateTempSubdirectory("teletome-").FullName;

    static string Write(string json)
    {
        var root = Temp();
        File.WriteAllText(Path.Combine(root, "result.json"), json, new UTF8Encoding(false));
        return root;
    }
}
