namespace Teletome.Core.Model;

/* Один экспорт, из которых склеен чат: откуда читается, за какой период и что в нём не выгружено. Период —
   от первого до последнего сообщения именно этого экспорта (до склейки) */
public sealed record ChatSource(IExportStorage Storage, string DisplayName, string Location, DateTime? First, DateTime? Last,
    int MessageCount, int MissingFiles);

/* Период, в котором покрытия двух экспортов пересекаются (номера — в Chat.Sources) */
public sealed record SourceOverlap(int SourceA, int SourceB, DateTime From, DateTime To);

/* Пропуск: время между покрытиями источников, которого нет ни в одном. BeforeIndex и AfterIndex — номера сообщений в
   ленте по обе стороны пропуска (AfterIndex = BeforeIndex + 1) */
public sealed record ChatGap(DateTime From, DateTime To, int BeforeIndex, int AfterIndex)
{
    public TimeSpan Length => To - From;
}

/* Стык: место в ленте, где сообщение взято из другого экспорта, чем предыдущее */
public sealed record Seam(int Index, int FromSource, int ToSource);

/* Итог склейки: что нашлось повторного, заменено и дополнено. У чата из одного экспорта всё по нулям */
public sealed record MergeSummary(
    int TotalMessages,
    int Duplicates,
    int EditedReplaced,
    int MediaFilled,
    IReadOnlyList<SourceOverlap> Overlaps,
    IReadOnlyList<ChatGap> Gaps)
{
    public static MergeSummary Single(int count) => new(count, 0, 0, 0, [], []);
}
