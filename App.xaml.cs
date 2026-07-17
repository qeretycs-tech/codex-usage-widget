using System.Threading;
using System.Windows;

namespace CodexUsageWidget;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private bool _ownsSingleInstance;

    public App()
    {
        // Some sandboxed launchers omit WINDIR even though SystemRoot is present.
        // WPF's font cache expects a valid Windows directory during first use.
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WINDIR")))
        {
            var systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
            if (!string.IsNullOrWhiteSpace(systemRoot))
            {
                Environment.SetEnvironmentVariable("WINDIR", systemRoot);
            }
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstance = new Mutex(true, "Local\\CodexUsageWidget-87D45B32-BCF8-44E5-8F9B-36E9BB488F4F", out var isFirstInstance);
        _ownsSingleInstance = isFirstInstance;
        if (!isFirstInstance)
        {
            MessageBox.Show("Codex 用量悬浮窗已经在运行。", "Codex 用量", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsSingleInstance)
        {
            _singleInstance?.ReleaseMutex();
            _ownsSingleInstance = false;
        }

        _singleInstance?.Dispose();
        _singleInstance = null;
        base.OnExit(e);
    }
}
