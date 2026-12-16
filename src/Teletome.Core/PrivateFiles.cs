namespace Teletome.Core;

/* Переписка - личное: на Linux папки и файлы программы доступны только владельцу. На Windows это решают права профиля */
public static class PrivateFiles
{
    public static void CreateDirectory(string dir)
    {
        if (OperatingSystem.IsWindows()) { Directory.CreateDirectory(dir); return; }
        if (Directory.Exists(dir)) return;
        // .NET ставит права только последней папке, поэтому недостающие над ней создаём так же
        if (Path.GetDirectoryName(Path.GetFullPath(dir)) is { } parent) CreateDirectory(parent);
        Directory.CreateDirectory(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    /* Новый файл для записи; прежний с этим именем заменяется вместе с правами */
    public static FileStream Create(string path)
    {
        File.Delete(path);
        var o = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) o.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(path, o);
    }
}
