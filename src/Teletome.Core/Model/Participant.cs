namespace Teletome.Core.Model;

/* Участник чата — автор сообщений или действий. Id — как в экспорте («user123», «channel456»); у старых экспортов и
   удалённых аккаунтов идентификатора может не быть — тогда участник узнаётся по имени */
public sealed class Participant(string id, string name)
{
    public string Id { get; } = id;

    /* Имя из последнего сообщения: человек мог переименоваться, показываем как сейчас */
    public string Name { get; internal set; } = name;

    public int MessageCount { get; internal set; }
    public DateTime? First { get; internal set; }
    public DateTime? Last { get; internal set; }

    /* Канал пишет от своего имени — для пузырей и списка участников это не человек */
    public bool IsChannel => Id.StartsWith("channel", StringComparison.Ordinal);

    /* Инициалы для кружка-аватара: «Анна Петрова» → «АП», «Здесь был памятник» → «ЗБ» */
    public string Initials
    {
        get
        {
            var words = Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetterOrDigit(w[0])).ToArray();
            return words.Length switch
            {
                0 => "?",
                1 => char.ToUpperInvariant(words[0][0]).ToString(),
                _ => string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0])),
            };
        }
    }

    /* Номер цвета аватара 0–6, как у Telegram: от идентификатора, а не от имени — цвет не меняется при переименовании */
    public int ColorIndex
    {
        get
        {
            var digits = new string(Id.Where(char.IsDigit).ToArray());
            if (digits.Length > 0 && long.TryParse(digits[^Math.Min(digits.Length, 15)..], out var n)) return (int)(n % 7);
            return (int)((uint)Id.Aggregate(17, (h, c) => h * 31 + c) % 7);
        }
    }

    public override string ToString() => Name;
}
