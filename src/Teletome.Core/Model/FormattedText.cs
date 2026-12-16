namespace Teletome.Core.Model;

/* Вид фрагмента текста — как в разметке Telegram (text_entities). Незнакомый вид из новой версии Telegram Desktop
   становится Plain: текст не теряется, теряется только оформление */
public enum SpanKind
{
    Plain,
    Bold,
    Italic,
    Underline,
    Strikethrough,
    Spoiler,
    Code,
    Pre,
    Link,
    TextLink,
    Mention,
    MentionName,
    Hashtag,
    Cashtag,
    BotCommand,
    Email,
    Phone,
    BankCard,
    Blockquote,
    CustomEmoji,
}

/* Фрагмент текста с оформлением. Href — адрес ссылки (у Link — сам текст, у TextLink — из экспорта, у Email/Phone —
   mailto:/tel:), Language — язык блока кода, UserId — у упоминания без @имени, DocumentId — файл своего эмодзи */
public sealed record TextSpan(SpanKind Kind, string Text, string? Href = null, string? Language = null, long? UserId = null,
    string? DocumentId = null)
{
    /* Адрес, по которому можно перейти (ссылка, почта, телефон), или null */
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Target => Kind switch
    {
        SpanKind.Link => Text.Contains("://", StringComparison.Ordinal) ? Text : "https://" + Text,
        SpanKind.TextLink => Href,
        SpanKind.Email => "mailto:" + Text,
        SpanKind.Phone => "tel:" + new string(Text.Where(c => char.IsDigit(c) || c == '+').ToArray()),
        _ => null,
    };
}

/* Текст сообщения: фрагменты по порядку. Plain — весь текст без оформления (для поиска, выгрузки, CSV) */
public sealed class FormattedText
{
    public static readonly FormattedText Empty = new([]);

    public FormattedText(IReadOnlyList<TextSpan> spans)
    {
        Spans = spans;
        Plain = string.Concat(spans.Select(s => s.Text));
    }

    public IReadOnlyList<TextSpan> Spans { get; }
    public string Plain { get; }
    public bool IsEmpty => Plain.Length == 0;

    /* Текст без того, что спрятано под спойлером: для списков, где его нельзя открыть нажатием */
    public string Masked => Spans.Any(s => s.Kind == SpanKind.Spoiler) ? string.Concat(Spans.Select(s => s.Kind == SpanKind.Spoiler ? "•••" : s.Text)) : Plain;

    /* Все ссылки текста: и видимые адреса, и скрытые под словом */
    public IEnumerable<TextSpan> Links => Spans.Where(s => s.Kind is SpanKind.Link or SpanKind.TextLink && !string.IsNullOrWhiteSpace(s.Target));

    public override string ToString() => Plain;
}
