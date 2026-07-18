using System.IO;

namespace CodexUsageWidget.Services;

public sealed class BackgroundVideoService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mpg", ".mpeg",
    };

    private static string BackgroundDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexUsageWidget",
        "backgrounds");

    public static bool IsSupportedPath(string path)
        => SupportedExtensions.Contains(Path.GetExtension(path));

    public string ImportOriginal(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("没有找到所选背景视频。", sourcePath);
        if (!IsSupportedPath(sourcePath))
            throw new NotSupportedException("不支持此视频文件扩展名。");

        Directory.CreateDirectory(BackgroundDirectory);
        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        var destinationPath = Path.Combine(
            BackgroundDirectory,
            $"background-video-{DateTime.Now:yyyyMMdd-HHmmss-fff}{extension}");

        // Keep the source bytes, resolution, frame rate and codec untouched.
        File.Copy(sourcePath, destinationPath, overwrite: false);
        return destinationPath;
    }
}
