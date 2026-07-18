using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CodexUsageWidget.Services;

public sealed class ScreenCaptureProtectionController : IDisposable
{
    private const uint WdaNone = 0x00000000;
    private const uint WdaExcludeFromCapture = 0x00000011;

    private readonly Window _window;
    private bool _enabled;
    private bool _disposed;

    public ScreenCaptureProtectionController(Window window, bool enabled)
    {
        _window = window;
        _enabled = enabled;
        _window.SourceInitialized += Window_SourceInitialized;
    }

    public bool SetEnabled(bool enabled)
    {
        _enabled = enabled;
        return Apply();
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
        => Apply();

    private bool Apply()
    {
        var handle = new WindowInteropHelper(_window).Handle;
        if (handle == IntPtr.Zero) return true;
        return SetWindowDisplayAffinity(handle, _enabled ? WdaExcludeFromCapture : WdaNone);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _window.SourceInitialized -= Window_SourceInitialized;
        if (_enabled)
        {
            _enabled = false;
            Apply();
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(IntPtr windowHandle, uint affinity);
}
