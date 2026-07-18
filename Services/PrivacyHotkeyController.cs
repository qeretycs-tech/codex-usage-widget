using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CodexUsageWidget.Services;

public sealed class PrivacyHotkeyController : IDisposable
{
    private const int HotkeyId = 0x4348;
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VirtualKeyH = 0x48;

    private readonly Window _window;
    private readonly Action _togglePrivacy;
    private HwndSource? _source;
    private bool _registered;
    private bool _disposed;

    public PrivacyHotkeyController(Window window, Action togglePrivacy)
    {
        _window = window;
        _togglePrivacy = togglePrivacy;
        _window.SourceInitialized += Window_SourceInitialized;
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(_window).Handle;
        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(WindowHook);
        _registered = RegisterHotKey(handle, HotkeyId, ModControl | ModAlt, VirtualKeyH);
    }

    private IntPtr WindowHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            _togglePrivacy();
            handled = true;
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _window.SourceInitialized -= Window_SourceInitialized;
        if (_source is not null)
        {
            if (_registered) UnregisterHotKey(_source.Handle, HotkeyId);
            _source.RemoveHook(WindowHook);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr windowHandle, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr windowHandle, int id);
}
