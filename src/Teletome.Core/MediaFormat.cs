namespace Teletome.Core;

/* Контейнер медиафайла по первым байтам (ревью 07.12, безопасность). Встроенному плееру (libvlc) отдаются только обычные
   самодостаточные контейнеры с явно заданным разборщиком: иначе VLC сам угадывает формат по содержимому, и файл из чужой
   выгрузки, помеченный как GIF, а на деле сетевой плейлист (HLS), заставит его сходить по адресу отправителя без нажатия.
   null — формат не распознан: такой файл встроенный плеер не играет */
public static class MediaFormat
{
    /* Сколько байт нужно для распознавания */
    public const int HeaderLength = 12;

    /* Имя разборщика libvlc для заголовка файла: mp4, mkv, ogg, es (MP3), wav, flac; null — не распознан */
    public static string? Demux(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 8 && h[4] == 'f' && h[5] == 't' && h[6] == 'y' && h[7] == 'p') return "mp4";   // MP4, MOV, M4A
        if (h.Length >= 4 && h[0] == 0x1A && h[1] == 0x45 && h[2] == 0xDF && h[3] == 0xA3) return "mkv"; // Matroska, WebM
        if (h.Length >= 4 && h[0] == 'O' && h[1] == 'g' && h[2] == 'g' && h[3] == 'S') return "ogg";     // голосовые Telegram (Opus)
        if (h.Length >= 4 && h[0] == 'f' && h[1] == 'L' && h[2] == 'a' && h[3] == 'C') return "flac";
        if (h.Length >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' && h[8] == 'W' && h[9] == 'A' && h[10] == 'V' && h[11] == 'E') return "wav";
        if (h.Length >= 3 && h[0] == 'I' && h[1] == 'D' && h[2] == '3') return "es";                     // MP3 с тегом
        if (h.Length >= 2 && h[0] == 0xFF && (h[1] & 0xE0) == 0xE0) return "es";                          // MP3 без тега
        return null;
    }

    /* Разборщик по началу потока; поток читается с текущего места */
    public static string? Demux(Stream s)
    {
        Span<byte> buf = stackalloc byte[HeaderLength];
        var n = 0;
        while (n < buf.Length && s.Read(buf[n..]) is var r && r > 0) n += r;
        return Demux(buf[..n]);
    }
}
