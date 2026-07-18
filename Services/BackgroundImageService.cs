using System.IO;
using System.Windows.Media.Imaging;

namespace CodexUsageWidget.Services;

public sealed class BackgroundImageService
{
    private static string BackgroundDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexUsageWidget",
        "backgrounds");

    public string ImportOriginal(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("没有找到所选背景图。", sourcePath);

        Directory.CreateDirectory(BackgroundDirectory);

        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        var destinationPath = Path.Combine(
            BackgroundDirectory,
            $"background-{DateTime.Now:yyyyMMdd-HHmmss-fff}{extension}");

        // Copying the original file keeps every source byte intact. There is no
        // resize, screenshot conversion, JPEG recompression or metadata rewrite.
        File.Copy(sourcePath, destinationPath, overwrite: false);
        return destinationPath;
    }

    public BitmapImage LoadAtNativeResolution(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("已保存的背景图不存在。", path);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        bitmap.StreamSource = stream;
        // Intentionally do not set DecodePixelWidth/DecodePixelHeight: WPF decodes
        // the source at its native pixel dimensions and only scales while drawing.
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
