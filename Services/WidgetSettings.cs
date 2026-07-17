using System.IO;
using System.Text.Json;

namespace CodexUsageWidget.Services;

public sealed class WidgetSettings
{
    public string? CodexPath { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public double WindowWidth { get; set; } = 560;
    public double WindowHeight { get; set; } = 760;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public string ThemeName { get; set; } = "deep-space";
    public double GlassOpacity { get; set; } = 0.82;
    public double BackgroundBlur { get; set; } = 16;
    public bool GlassEnabled { get; set; } = true;
    public string? ThemeBackgroundPath { get; set; }

    private static string SettingsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexUsageWidget");

    private static string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    public static WidgetSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                return JsonSerializer.Deserialize<WidgetSettings>(File.ReadAllText(SettingsPath)) ?? new WidgetSettings();
            }
        }
        catch
        {
            // Corrupt or inaccessible settings should never prevent the widget from opening.
        }

        return new WidgetSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            var temporaryPath = SettingsPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryPath, SettingsPath, overwrite: true);
        }
        catch
        {
            // A locked or read-only settings directory should not terminate the widget.
        }
    }

    public static string ImportThemeBackground(string sourcePath)
    {
        var fileInfo = new FileInfo(sourcePath);
        if (!fileInfo.Exists)
        {
            throw new FileNotFoundException("没有找到所选图片。", sourcePath);
        }
        if (fileInfo.Length > 25 * 1024 * 1024)
        {
            throw new InvalidOperationException("背景图片不能超过 25 MB。");
        }

        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (extension is not ".png" and not ".jpg" and not ".jpeg" and not ".bmp")
        {
            throw new InvalidOperationException("请选择 PNG、JPG、JPEG 或 BMP 图片。");
        }

        Directory.CreateDirectory(SettingsDirectory);
        var destination = Path.Combine(SettingsDirectory, "theme-background" + extension);
        var sourceFullPath = Path.GetFullPath(sourcePath);
        var destinationFullPath = Path.GetFullPath(destination);
        if (string.Equals(sourceFullPath, destinationFullPath, StringComparison.OrdinalIgnoreCase))
        {
            return destinationFullPath;
        }

        var temporaryPath = destinationFullPath + ".importing";
        File.Copy(sourceFullPath, temporaryPath, overwrite: true);

        foreach (var oldPath in Directory.EnumerateFiles(SettingsDirectory, "theme-background.*"))
        {
            if (!string.Equals(oldPath, temporaryPath, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(oldPath);
            }
        }

        File.Move(temporaryPath, destinationFullPath, overwrite: true);
        return destinationFullPath;
    }

    public static void DeleteThemeBackground()
    {
        if (!Directory.Exists(SettingsDirectory)) return;

        foreach (var path in Directory.EnumerateFiles(SettingsDirectory, "theme-background.*"))
        {
            File.Delete(path);
        }
    }
}
