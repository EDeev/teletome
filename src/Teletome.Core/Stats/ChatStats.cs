using Teletome.Core.Model;

namespace Teletome.Core;

/* Пары «ключ — число» для графиков и рейтингов */
public sealed record DayCount(DateOnly Day, int Count);
public sealed record WeekCount(DateOnly Week, int Count);   // Week — понедельник недели
public sealed record MonthCount(DateOnly Month, int Count);   // Month — первое число месяца
public sealed record YearCount(int Year, int Count);
public sealed record Named(string Name, int Count);

/* Серия дней подряд, когда в чате писали */
public sealed record Streak(int Days, DateOnly From, DateOnly To);

/* Тишина между двумя соседними сообщениями */
public sealed record Pause(DateTime Start, DateTime End)
{
    public TimeSpan Duration => End - Start;
}

/* Сообщение в рейтинге: самое длинное (Value — знаков), больше всего реакций (Value — реакций) */
public sealed record RankedMessage(Message Message, int Value);

/* Кто кому отвечает: ответы From на сообщения To (себе — отдельным числом) */
public sealed record ReplyPair(Participant From, Participant To, int Count);

/* С кем общается: сколько раз ответил ему (Out) и сколько раз ответили ему (In) */
public sealed record Relation(Participant With, int Out, int In)
{
    public int Total => Out + In;
}

/* Цифры одного участника за период. Считаются по всему периоду, даже если статистика отфильтрована по участнику:
   «начинает разговор» и «открывает день» имеют смысл только на фоне остальных */
public sealed record ParticipantStats(
    Participant Who,
    int Count,
    double Share,                               // доля от всех сообщений периода, 0…1
    double AverageLength,                       // средняя длина текста сообщения, знаков (сообщения без текста не считаются)
    int ConversationsStarted,                   // первое сообщение после паузы от StatsQuery.ConversationGap
    int DaysOpened,                             // первое сообщение дня
    int Replies,                                // сколько ответов на чужие сообщения написал
    int SelfReplies,                            // ответов самому себе
    TimeSpan? MedianReply,                      // медиана времени ответа на чужое сообщение
    IReadOnlyList<int> ReplyBuckets,            // ответы по корзинам времени, см. ChatStats.ReplyBucketTitles
    int Early,                                  // сообщений до StatsQuery.EarlyBeforeHour
    int Late,                                   // сообщений с StatsQuery.LateFromHour
    int ReactionsReceived,                      // реакции на его сообщения
    IReadOnlyList<int> ByHour,                  // 24
    IReadOnlyList<int> ByWeekday,               // 7, понедельник = 0
    IReadOnlyList<int> Weekly,                  // по неделям периода — столько же значений, сколько в ChatStats.ByWeek
    WeekCount? PeakWeek,
    IReadOnlyDictionary<MessageKind, int> ByKind,
    IReadOnlyList<Relation> TalksWith,
    Message? FirstMessage,
    Message? LastMessage,
    int TextMessages = 0);                      // сообщений с текстом — к ним относится AverageLength

/* Статистика чата. Всё считает библиотека — интерфейс только рисует. Если задан участник (StatsQuery.ParticipantId), итоги,
   графики и рейтинги — по его сообщениям; список Participants остаётся полным, а его цифры лежат ещё и в Person */
public sealed record ChatStats
{
    public static readonly IReadOnlyList<string> ReplyBucketTitles = ["до 5 мин", "5–30 мин", "30 мин–2 ч", "2–8 ч", "8 ч–сутки", "дольше"];
    public static readonly IReadOnlyList<string> LengthBucketTitles = ["до 10", "10–30", "30–60", "60–120", "120+"];

    public required StatsQuery Query { get; init; }

    // ---- сводка ----
    public int Total { get; init; }                 // сообщений (без служебных)
    public int ServiceCount { get; init; }          // служебных за период (при фильтре по участнику — 0)
    public DateTime? First { get; init; }           // первое и последнее сообщение, вошедшее в статистику
    public DateTime? Last { get; init; }
    public DateOnly? PeriodFrom { get; init; }      // календарный период: заданный, но не шире самого чата
    public DateOnly? PeriodTo { get; init; }
    public int PeriodDays { get; init; }
    public int ActiveDays { get; init; }
    public double AveragePerDay { get; init; }      // за календарный период, а не за дни с сообщениями
    public double AveragePerActiveDay { get; init; }   // за дни, в которые писали
    public Streak? LongestStreak { get; init; }
    public IReadOnlyList<Pause> LongestPauses { get; init; } = [];   // три самые долгие
    public TimeSpan? MedianReply { get; init; }

    // ---- когда пишут ----
    public IReadOnlyList<DayCount> ByDay { get; init; } = [];        // все дни периода, включая нули
    public IReadOnlyList<WeekCount> ByWeek { get; init; } = [];      // все недели, неделя с понедельника
    public IReadOnlyList<IReadOnlyList<int>> Heat { get; init; } = [];   // [день недели, пн = 0][час]
    public IReadOnlyList<MonthCount> ByMonth { get; init; } = [];    // от первого до последнего месяца периода, включая нули
    public IReadOnlyList<YearCount> ByYear { get; init; } = [];
    public IReadOnlyList<int> ByHour { get; init; } = [];            // 24
    public IReadOnlyList<int> ByWeekday { get; init; } = [];         // 7, понедельник = 0
    public IReadOnlyList<DayCount> TopDays { get; init; } = [];

    // ---- участники ----
    public IReadOnlyList<ParticipantStats> Participants { get; init; } = [];   // по числу сообщений
    public ParticipantStats? Person { get; init; }
    public IReadOnlyList<ReplyPair> ReplyPairs { get; init; } = [];
    public int SelfReplies { get; init; }

    // ---- ответы, длина, пересылки, правки ----
    public int ReplyCount { get; init; }            // сообщений, написанных в ответ на что-то
    public double ReplyShare { get; init; }         // ReplyCount / Total
    public int RepliesToOthers { get; init; }       // из них — на чужие сообщения, попавшие в экспорт (по ним время ответа)
    public IReadOnlyList<int> ReplyBuckets { get; init; } = [];
    public IReadOnlyList<int> LengthBuckets { get; init; } = [];
    public IReadOnlyList<RankedMessage> LongestMessages { get; init; } = [];
    public int ForwardedCount { get; init; }
    public IReadOnlyList<Named> ForwardSources { get; init; } = [];
    public int EditedCount { get; init; }
    public double EditedShare { get; init; }

    // ---- виды сообщений и медиа ----
    public IReadOnlyDictionary<MessageKind, int> ByKind { get; init; } = new Dictionary<MessageKind, int>();   // по убыванию, с текстовыми
    public int MediaMessages { get; init; }         // всё, кроме текста
    public int MissingFiles { get; init; }

    // ---- ссылки и сайты ----
    public int Links { get; init; }                 // ссылок в текстах и кнопках
    public int LinkMessages { get; init; }          // сообщений хотя бы с одной
    public IReadOnlyList<Named> Domains { get; init; } = [];

    // ---- реакции ----
    public int ReactionsTotal { get; init; }
    public IReadOnlyList<Named> ReactionsByEmoji { get; init; } = [];   // своё эмодзи — одной строкой «★»
    public IReadOnlyList<RankedMessage> MostReacted { get; init; } = [];

    // ---- слова ----
    public IReadOnlyList<Named> Words { get; init; } = [];
    public IReadOnlyList<Named> Hashtags { get; init; } = [];
    public IReadOnlyList<Named> Mentions { get; init; } = [];
    public IReadOnlyList<Named> Emoji { get; init; } = [];          // эмодзи в тексте, не реакции; по графемам

    /* Участники по числу сообщений — как в первой версии статистики */
    public IReadOnlyList<(Participant Who, int Count)> ByAuthor => Participants.Select(p => (p.Who, p.Count)).ToList();

    public static ChatStats Of(Chat chat, StatsQuery? query = null) => StatsCalculator.Compute(chat, query ?? new StatsQuery());
}
