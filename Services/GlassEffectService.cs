using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace CodexUsageWidget.Services;

internal static class GlassEffectService
{
    private enum AccentState
    {
        Disabled = 0,
        EnableBlurBehind = 3,
        EnableAcrylicBlurBehind = 4,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(
        IntPtr windowHandle,
        ref WindowCompositionAttributeData data);

    public static bool Apply(Window window, bool enabled, Color tint, double opacity)
    {
        if (!OperatingSystem.IsWindows()) return false;

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return false;

        var alpha = enabled
            ? (byte)Math.Clamp(Math.Round(opacity * 190), 0, 220)
            : (byte)0;
        var gradientColor = (uint)(alpha << 24 | tint.B << 16 | tint.G << 8 | tint.R);
        var policy = new AccentPolicy
        {
            AccentState = enabled ? AccentState.EnableAcrylicBlurBehind : AccentState.Disabled,
            AccentFlags = enabled ? 2 : 0,
            GradientColor = gradientColor,
        };

        var size = Marshal.SizeOf<AccentPolicy>();
        var pointer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(policy, pointer, fDeleteOld: false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = 19, // WCA_ACCENT_POLICY
                Data = pointer,
                SizeOfData = size,
            };
            return SetWindowCompositionAttribute(handle, ref data) != 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }
}
