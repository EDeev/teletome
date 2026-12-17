using System.Text.Json;
using System.Text.Json.Serialization;

namespace Teletome.App.Services;

public enum ThemeMode { System, Light, Dark }

/* Формат даты: «1 декабря 2026», «01.12.2026», «2026-12-01» */
public enum DateFormat { Long, Short, Iso }

/* Недавний экспорт: что открывали, где остановились. Пути — несколько, если чат склеен из нескольких экспортов */
public sealed record RecentChat(IReadOnlyList<string> Paths, string Name, string Kind, DateTime Opened, int? AnchorMessageId = null, long? ChatId = null);

/* Настройки пользователя — JSON в папке приложения. Неизвестные поля и битый файл не роняют приложение: берутся значения
   по умолчанию, а причина видна в настройках (LoadProblem) */
public sealed class AppSettings
{
    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /* Масштаб всего интерфейса, %: 80, 90, 100, 110, 125, 150 (Ctrl + колёсико, Ctrl + «+» / «−», Ctrl + 0) */
    public int Zoom { get; set; } = 100;

    /* Размер текста сообщений, %: 93, 100, 113, 127 (14, 15, 17 и 19 пт) */
    public int TextScale { get; set; } = 100;

    public bool Time24 { get; set; } = true;
    public DateFormat DateFormat { get; set; } = DateFormat.Long;
    public bool Wallpaper { get; set; } = true;
    public bool OpenLast { get; set; } = true;

    /* Скрытый текст (спойлеры) виден сразу, без щелчка */
    public bool ShowSpoilers { get; set; }

    /* Поиск: «е» и «ё» одинаково, другие формы слова, различать регистр */
    public bool SearchFoldYo { get; set; } = true;
    public bool SearchWordForms { get; set; } = true;
    public bool SearchMatchCase { get; set; }

    /* Кружки и GIF играют сами, без звука, пока на экране */
    public bool Autoplay { get; set; } = true;

    /* Скорость, с которой начинают играть голосовые: 1, 1,5 или 2 */
    public double VoiceSpeed { get; set; } = 1;

    /* Куда по умолчанию сохранять сессии, CSV и картинки статистики; null — куда предложит система */
    public string? SaveFolder { get; set; }

    /* Спрашивать перед открытием файла выгрузки в другой программе (программы и скрипты не открываются вовсе) */
    public bool ConfirmOpen { get; set; } = true;

    /* Помнить недавние выгрузки на стартовом экране и в списке */
    public bool RememberRecent { get; set; } = true;

    /* «Кто я» по чатам: ключ чата (ChatKey) → идентификатор участника; его сообщения — справа */
    public Dictionary<string, string> Me { get; set; } = [];

    /* Недавние до версии 1.1. Теперь чаты живут в библиотеке (LibraryStore), отсюда она собирается при первом запуске */
    public List<RecentChat> Recent { get; set; } = [];

    /* Избранное открывается снизу, как чат. Внизу - добавленное последним; true - наоборот, самое старое */
    public bool FavoritesOldestLast { get; set; }

    /* Сохранять копию каждого открытого чата в папку программы */
    public bool AlwaysSaveCopy { get; set; }
}

public sealed class SettingsStore(string directory)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public string DirectoryPath => directory;
    public string FilePath => Path.Combine(directory, "settings.json");
    public string? LoadProblem { get; private set; }

    public static SettingsStore ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "Teletome"));

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json) ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            LoadProblem = $"Настройки не прочитались ({e.Message}) — взяты значения по умолчанию";
            return new AppSettings();
        }
    }

    /* Атомарно: во временный файл и замена — оборванная запись не портит прежние настройки */
    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(directory);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Json));
        File.Move(tmp, FilePath, overwrite: true);
    }
}
