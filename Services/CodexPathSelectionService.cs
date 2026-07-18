using System.Windows;
using Microsoft.Win32;

namespace CodexUsageWidget.Services;

public sealed class CodexPathSelectionService
{
    public string? Choose(Window owner)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 Codex CLI",
            Filter = "Codex CLI (codex.exe)|codex.exe|可执行文件 (*.exe)|*.exe",
            CheckFileExists = true,
        };

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }
}
