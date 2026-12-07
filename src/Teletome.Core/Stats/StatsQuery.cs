namespace Teletome.Core;

/* Что считать: период (дни, включительно), участник и пороги «жаворонков», «сов» и начала разговора.
   Статистика по участнику — та же модель, отфильтрованная по его сообщениям, плюс его личные цифры (ChatStats.Person) */
public sealed record StatsQuery
{
    public DateOnly? Since { get; init; }
    public DateOnly? Until { get; init; }

    /* Participant.Id; null — весь чат */
    public string? ParticipantId { get; init; }

    /* Пауза, после которой сообщение считается началом нового разговора */
    public TimeSpan ConversationGap { get; init; } = TimeSpan.FromHours(4);

    /* «Жаворонки» пишут до этого часа (не включая), «совы» — начиная с этого */
    public int EarlyBeforeHour { get; init; } = 11;
    public int LateFromHour { get; init; } = 18;

    /* Сколько записей в коротких рейтингах: рекордные дни, самые длинные сообщения, больше всего реакций */
    public int Top { get; init; } = 5;

    /* Сколько записей в длинных списках: слова, хэштеги, упоминания, эмодзи, сайты, источники пересылок */
    public int ListSize { get; init; } = 50;
}
