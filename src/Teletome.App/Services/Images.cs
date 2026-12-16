using Avalonia.Media.Imaging;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.Services;

/* Картинки ленты: уменьшенные копии, декодируются в фоне, недавние держатся в кеше (200 МБ, на телефоне 80). Большие каналы —
   тысячи фото, все в памяти не поместятся; лента виртуализирована и просит только видимые */
public sealed class ImageCache
{
    static readonly long Capacity = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? 80L << 20 : 200L << 20;
    long held;
    static long Weight(Bitmap b) => 4L * b.PixelSize.Width * b.PixelSize.Height;
    readonly Dictionary<string, LinkedListNode<(string Key, Bitmap Bitmap)>> map = new();
    readonly LinkedList<(string Key, Bitmap Bitmap)> order = new();
    readonly object gate = new();
    readonly SemaphoreSlim decode = new(2);   // не больше двух декодирований сразу — на телефоне память и процессор не резиновые

    /* Своё эмодзи реакции: картинка-стикер (.webp/.png) из выгрузки; анимированные (.webm, .tgs) — первым кадром через
       плеер, если он есть (PlayerService.FrameAsync), иначе null — останется значок */
    public async Task<Bitmap?> LoadReactionAsync(Chat chat, MediaFile file)
    {
        var ext = Path.GetExtension(file.Path ?? "").ToLowerInvariant();
        if (ext is ".webp" or ".png" or ".jpg" or ".jpeg") return await LoadAsync(chat, file, 40);
        if (ext == ".webm" && ReactionFrames is { } frames && chat.LocalPath(file) is { } local) return await frames(local);
        return null;
    }

    /* Первый кадр анимации (.webm) — даёт плеер, когда он подключён */
    public static Func<string, Task<Bitmap?>>? ReactionFrames { get; set; }

    public async Task<Bitmap?> LoadAsync(Chat chat, MediaFile? file, int width)
    {
        if (file is null || !chat.Exists(file)) return null;
        var key = $"{chat.Sources[Math.Clamp(file.Source, 0, chat.Sources.Count - 1)].Location}|{file.Path}|{width}";
        lock (gate)
            if (map.TryGetValue(key, out var hit)) { order.Remove(hit); order.AddFirst(hit); return hit.Value.Bitmap; }
        await decode.WaitAsync();
        try
        {
            var bitmap = await Task.Run(() =>
            {
                try
                {
                    using var s = chat.OpenMedia(file);
                    return width > 0 ? Bitmap.DecodeToWidth(s, width, BitmapInterpolationMode.MediumQuality) : new Bitmap(s);
                }
                catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException or NotSupportedException)
                {
                    return null;   // файл повреждён или формат не картинка — в ленте останется заглушка
                }
            });
            if (bitmap is null) return null;
            lock (gate)
            {
                if (map.TryGetValue(key, out var raced)) return raced.Value.Bitmap;
                map[key] = order.AddFirst((key, bitmap));
                held += Weight(bitmap);
                while (held > Capacity && order.Count > 1)
                {
                    var last = order.Last!;
                    held -= Weight(last.Value.Bitmap);
                    order.RemoveLast();
                    map.Remove(last.Value.Key);
                }
            }
            return bitmap;
        }
        finally { decode.Release(); }
    }
}
