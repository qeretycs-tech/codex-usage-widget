using System.IO;

namespace CodexUsageWidget.Services;

public sealed class BackgroundMediaStorage
{
    private static string ManagedDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexUsageWidget",
        "backgrounds");

    public bool IsManagedCopy(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;

        var root = Path.GetFullPath(ManagedDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var candidate = Path.GetFullPath(path);
        return candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    public bool TryDeleteManagedCopy(string? path, out string? error)
    {
        error = null;
        if (!IsManagedCopy(path)) return false;

        try
        {
            if (File.Exists(path)) File.Delete(path);
            return true;
        }
        catch (Exception exception)
        {
            error = exception.GetBaseException().Message;
            return false;
        }
    }
}
