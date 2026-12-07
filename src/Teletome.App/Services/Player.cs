using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using LibVLCSharp.Shared;
using Teletome.Core;
using Teletome.Core.Model;

namespace Teletome.App.Services;

/* Встроенный плеер на libvlc (решение владельца 03.12): видео, кружки, GIF, голосовые и аудио играют прямо в приложении.
   Кадры видео libvlc отдаёт в память (видео-обратные вызовы), оттуда — в WriteableBitmap: так плеер работает одинаково в
   окне и на телефоне и не зависит от VideoView (он собран под Avalonia 11). Одновременно играет что-то одно.
   Нет libvlc (на Linux — пакеты libvlc5 и vlc-plugin-base) — Available = false, файлы открываются системным плеером */
public sealed partial class Player : ObservableObject, IDisposable
{
    const int MaxWidth = 1280;
    static readonly Lazy<(LibVLC? Lib, string? Problem)> lib = new(Init);

    MediaPlayer? mp;
    Media? media;
    Stream? source;

    /* Время и позиция — 10 раз в секунду, пока играет: у звука libvlc сообщает время раз в секунду, волна шла бы рывками */
    readonly DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(100) };

    long lastTime = -1;
    readonly System.Diagnostics.Stopwatch sinceTime = new();

    public Player() => ticker.Tick += (_, _) =>
    {
        if (mp is not { IsPlaying: true } p) return;
        if (p.Length > 0) LengthMs = p.Length;
        // Между отметками libvlc досчитываем по часам (не дальше следующей секунды и конца файла)
        var t = p.Time;
        if (t != lastTime) { lastTime = t; sinceTime.Restart(); }
        var now = t <= 0 ? 0 : Math.Min(t + Math.Min(sinceTime.ElapsedMilliseconds, 1000), LengthMs > 0 ? LengthMs : long.MaxValue);
        TimeMs = now;
        Position = LengthMs > 0 ? Math.Clamp((double)now / LengthMs, 0, 1) : p.Position;
    };

    public static bool Available => lib.Value.Lib is not null;

    /* Почему встроенный плеер недоступен — для сообщения пользователю */
    public static string? Problem => lib.Value.Problem;

    static (LibVLC?, string?) Init()
    {
        try
        {
            // В Ubuntu системная библиотека — libvlc.so.5 (короткое libvlc.so даёт только пакет разработчика libvlc-dev):
            // подсказываем загрузчику полное имя
            if (OperatingSystem.IsLinux())
                NativeLibrary.SetDllImportResolver(typeof(LibVLC).Assembly, (name, _, _) =>
                    name switch
                    {
                        "libvlc" when NativeLibrary.TryLoad("libvlc.so.5", out var h) => h,
                        "libvlccore" when NativeLibrary.TryLoad("libvlccore.so.9", out var h) => h,
                        _ => IntPtr.Zero,
                    });
            LibVLCSharp.Shared.Core.Initialize();
            return (new LibVLC("--no-video-title-show", "--quiet"), null);
        }
        catch (Exception e) when (e is VLCException or DllNotFoundException or TypeInitializationException or InvalidOperationException or BadImageFormatException)
        {
            return (null, OperatingSystem.IsLinux()
                ? "Встроенный плеер недоступен: нет библиотеки libvlc. Установите её: sudo apt install libvlc5 vlc-plugin-base"
                : "Встроенный плеер недоступен: " + e.Message);
        }
    }

    /* Что сейчас открыто (сообщение) — по нему пузырь знает, что играет именно он */
    [ObservableProperty] public partial MediaMessage? Current { get; private set; }
    [ObservableProperty] public partial bool IsPlaying { get; private set; }
    [ObservableProperty] public partial double Position { get; private set; }
    [ObservableProperty] public partial long TimeMs { get; private set; }
    [ObservableProperty] public partial long LengthMs { get; private set; }
    [ObservableProperty] public partial Bitmap? Frame { get; private set; }
    [ObservableProperty] public partial string? Error { get; private set; }

    /* Скорость воспроизведения звука: 1, 1,5, 2; меняется и на ходу */
    [ObservableProperty] public partial float Rate { get; set; } = 1;

    partial void OnRateChanged(float value) { if (sink is null) mp?.SetRate(value); }

    public string TimeText => $"{Duration.Format((int)(TimeMs / 1000))} / {Duration.Format((int)(LengthMs / 1000))}";

    partial void OnTimeMsChanged(long value) => OnPropertyChanged(nameof(TimeText));
    partial void OnLengthMsChanged(long value) => OnPropertyChanged(nameof(TimeText));

    /* Открыть и сразу играть. video — показывать кадры; loop — по кругу без звука (GIF) */
    public bool Play(Chat chat, MediaMessage message, bool video, bool loop = false)
    {
        if (lib.Value.Lib is not { } libvlc) { Error = Problem; return false; }
        Stop();
        Error = null;
        try
        {
            // Формат — по первым байтам, разборщик задаётся явно: VLC не угадывает формат сам и не идёт в сеть за
            // плейлистом из чужой выгрузки (Teletome.Core.MediaFormat)
            string? demux;
            using (var head = chat.OpenMedia(message.File)) demux = MediaFormat.Demux(head);
            if (demux is null) { Error = "Это не обычное видео или звук: встроенный плеер такой файл не играет. Откройте его системным плеером"; return false; }
            media = chat.LocalPath(message.File) is { } local
                ? new Media(libvlc, local, FromType.FromPath)
                : new Media(libvlc, new StreamMediaInput(source = chat.OpenMedia(message.File)));
            media.AddOption(":demux=" + demux);
            if (loop) media.AddOption(":input-repeat=65535");
            var player = mp = new MediaPlayer(media) { Mute = loop };
            if (video)
            {
                // Своё хранилище кадров у каждого воспроизведения: обратные вызовы прежнего плеера, ещё не остановленного в
                // фоне, пишут в свой буфер, а не в буфер нового (иначе запись за пределы памяти при смене размера кадра)
                var s = sink = new FrameSink(this);
                player.SetVideoFormatCallbacks(s.Format, s.Cleanup);
                player.SetVideoCallbacks(s.Lock, null, s.Display);
            }
            // События запоздавшего прежнего плеера отбрасываются — у него уже другой «текущий»
            void On(Action a) => Ui(() => { if (ReferenceEquals(mp, player)) a(); });
            player.TimeChanged += (_, e) => On(() => { TimeMs = e.Time; Position = LengthMs > 0 ? (double)e.Time / LengthMs : 0; });
            player.LengthChanged += (_, e) => On(() => LengthMs = e.Length);
            player.Playing += (_, _) => On(() => { IsPlaying = true; ticker.Start(); player.SetRate(video ? 1 : Rate); });   // скорость — только у звука
            player.Paused += (_, _) => On(() => { IsPlaying = false; ticker.Stop(); });
            player.Stopped += (_, _) => On(() => { IsPlaying = false; ticker.Stop(); });
            player.EndReached += (_, _) => On(() => { IsPlaying = false; ticker.Stop(); Position = 1; TimeMs = LengthMs; });
            player.EncounteredError += (_, _) => On(() => { IsPlaying = false; Error = "Файл не воспроизводится — откройте его системным плеером"; });
            Current = message;
            LengthMs = (message.DurationSeconds ?? 0) * 1000L;
            TimeMs = 0;
            Position = 0;
            return player.Play();
        }
        catch (Exception e) when (e is IOException or VLCException or FileNotFoundException)
        {
            Error = "Не удалось открыть файл: " + e.Message;
            Stop();
            return false;
        }
    }

    public void Toggle()
    {
        if (mp is null) return;
        if (mp.State == VLCState.Ended) { mp.Stop(); mp.Play(); return; }
        mp.Pause();
    }

    public void Seek(double position)
    {
        if (mp is null) return;
        if (mp.State == VLCState.Ended) { mp.Stop(); mp.Play(); }
        mp.Position = (float)Math.Clamp(position, 0, 1);
    }

    FrameSink? sink;

    public void Stop()
    {
        var old = mp;
        var oldSink = sink;
        mp = null;
        sink = null;
        if (old is not null)
        {
            // Остановка libvlc ждёт свои потоки — не на потоке интерфейса, иначе окно подвиснет. Буфер кадров освобождается
            // только после Dispose плеера: тогда его обратные вызовы уже не придут
            var m = media;
            var s = source;
            Task.Run(() =>
            {
                old.Stop();
                old.Dispose();
                oldSink?.Free();
                m?.Dispose();
                s?.Dispose();
            });
        }
        media = null;
        source = null;
        Current = null;
        IsPlaying = false;
        ticker.Stop();
        Frame = null;
    }

    /* Кадры одного воспроизведения: буфер, куда libvlc пишет кадр, и картинка, куда он копируется для показа */
    sealed class FrameSink(Player owner)
    {
        readonly object gate = new();
        IntPtr buffer;
        int width, height, pitch;
        WriteableBitmap? bitmap;
        volatile bool pending;
        bool freed;

        public uint Format(ref IntPtr opaque, IntPtr chroma, ref uint w, ref uint h, ref uint pitches, ref uint lines)
        {
            // RV32 (BGRA) — то, что берёт WriteableBitmap; большие кадры уменьшаем — на экране они всё равно меньше
            if (w > MaxWidth) { h = (uint)(h * MaxWidth / w); w = MaxWidth; }
            Marshal.Copy("RV32"u8.ToArray(), 0, chroma, 4);
            int fw = (int)w, fh = (int)h;
            lock (gate)
            {
                if (freed) return 0;
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                width = fw;
                height = fh;
                pitch = fw * 4;
                buffer = Marshal.AllocHGlobal(pitch * height);
            }
            pitches = (uint)(fw * 4);
            lines = (uint)fh;
            Ui(() => { lock (gate) bitmap = freed ? null : new WriteableBitmap(new PixelSize(fw, fh), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque); });
            return 1;
        }

        public void Cleanup(ref IntPtr opaque) { }

        public IntPtr Lock(IntPtr opaque, IntPtr planes)
        {
            Monitor.Enter(gate);
            Marshal.WriteIntPtr(planes, buffer);
            return IntPtr.Zero;
        }

        public void Display(IntPtr opaque, IntPtr picture)
        {
            Monitor.Exit(gate);
            if (pending) return;   // интерфейс не успевает — кадр пропускаем
            pending = true;
            Ui(Copy);
        }

        unsafe void Copy()
        {
            pending = false;
            WriteableBitmap? bmp;
            lock (gate)
            {
                if (freed || bitmap is null || buffer == IntPtr.Zero) return;
                bmp = bitmap;
                using var fb = bmp.Lock();
                var rows = Math.Min(height, fb.Size.Height);
                for (var y = 0; y < rows; y++)
                    Buffer.MemoryCopy((byte*)buffer + y * pitch, (byte*)fb.Address + y * fb.RowBytes, fb.RowBytes, Math.Min(pitch, fb.RowBytes));
            }
            if (!ReferenceEquals(owner.sink, this)) return;
            // Image перерисовывается по смене свойства: подставляем тот же кадр заново
            owner.Frame = null;
            owner.Frame = bmp;
        }

        public void Free()
        {
            lock (gate)
            {
                freed = true;
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                buffer = IntPtr.Zero;
            }
        }
    }

    static void Ui(Action a) => Dispatcher.UIThread.Post(a);

    // ---- первый кадр анимации (свои эмодзи .webm) ----

    static readonly Dictionary<string, Task<Bitmap?>> frames = [];

    public static Task<Bitmap?> FirstFrameAsync(string path)
    {
        lock (frames)
        {
            if (!frames.TryGetValue(path, out var t)) frames[path] = t = Task.Run(() => Grab(path));
            return t;
        }
    }

    static Bitmap? Grab(string path)
    {
        if (lib.Value.Lib is not { } libvlc) return null;
        string? demux;
        try { using var f = File.OpenRead(path); demux = MediaFormat.Demux(f); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        if (demux is null) return null;   // не обычный контейнер — первый кадр не берём (см. MediaFormat)
        using var m = new Media(libvlc, path, FromType.FromPath);
        m.AddOption(":demux=" + demux);
        using var p = new MediaPlayer(m) { Mute = true };
        var done = new ManualResetEventSlim();
        IntPtr buf = IntPtr.Zero;
        int w = 0, h = 0;
        Bitmap? result = null;
        p.SetVideoFormat("RV32", 64, 64, 64 * 4);
        buf = Marshal.AllocHGlobal(64 * 64 * 4);
        try
        {
            p.SetVideoCallbacks((_, planes) => { Marshal.WriteIntPtr(planes, buf); return IntPtr.Zero; }, null, (_, _) =>
            {
                if (done.IsSet) return;
                w = 64; h = 64;
                result = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, buf, new PixelSize(w, h), new Vector(96, 96), 64 * 4);
                done.Set();
            });
            p.Play();
            done.Wait(TimeSpan.FromSeconds(3));
            p.Stop();
        }
        finally { Marshal.FreeHGlobal(buf); }
        return result;
    }

    public void Dispose() => Stop();
}
