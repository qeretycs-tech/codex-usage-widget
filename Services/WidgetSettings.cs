using System.IO;
using System.Text.Json;

namespace CodexUsageWidget.Services;

public sealed class WidgetSettings
{
    public string? CodexPath { get; set; }
    public string? BackgroundImagePath { get; set; }
    public string? BackgroundMediaPath { get; set; }
    public string? BackgroundMediaKind { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public bool EdgeAutoHideEnabled { get; set; } = true;
    public bool RevealOnHover { get; set; } = true;
    public double GlassOpacity { get; set; } = 0.88;
    public double CardOpacity { get; set; } = 0.78;
    public double BackgroundBlur { get; set; } = 16;
    public double BackgroundImageOpacity { get; set; } = 1;
    public bool GlassEnabled { get; set; } = true;
    public bool PrivacyModeEnabled { get; set; }
    public bool HideMediaWhenInactive { get; set; }
    public bool CaptureProtectionEnabled { get; set; } = true;
    public double WindowWidth { get; set; } = 520;
    public double WindowHeight { get; set; } = 700;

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
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
