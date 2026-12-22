using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using HaruCalendar.Models;

namespace HaruCalendar.Services;

internal static class WindowPlacementService
{
    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoZOrder = 0x0004;

    public static void Restore(Window window, AppSettings settings)
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var preferred = FindPreferredScreen(settings.MonitorDeviceName, screens);
        var target = preferred
                     ?? System.Windows.Forms.Screen.PrimaryScreen
                     ?? screens[0];

        settings.IsUsingTemporaryMonitorFallback = preferred is null &&
                                                   !string.IsNullOrWhiteSpace(settings.MonitorDeviceName);
        RestoreToScreen(window, settings, target);
    }

    private static void RestoreToScreen(
        Window window,
        AppSettings settings,
        System.Windows.Forms.Screen target)
    {

        var currentDpi = GetDpi(target);
        var savedDpi = settings.MonitorDpi is >= 72 and <= 768 ? settings.MonitorDpi : 96;
        var scale = currentDpi / (double)savedDpi;
        var workArea = target.WorkingArea;

        var width = settings.WindowWidthPx is > 0
            ? (int)Math.Round(settings.WindowWidthPx.Value * scale)
            : (int)Math.Round(Math.Max(window.MinWidth, settings.WindowWidth) * currentDpi / 96d);
        var height = settings.WindowHeightPx is > 0
            ? (int)Math.Round(settings.WindowHeightPx.Value * scale)
            : (int)Math.Round(Math.Max(window.MinHeight, settings.WindowHeight) * currentDpi / 96d);

        width = FitToWorkArea(width, window.MinWidth, currentDpi, workArea.Width);
        height = FitToWorkArea(height, window.MinHeight, currentDpi, workArea.Height);

        var offsetX = settings.MonitorOffsetX is int storedX
            ? (int)Math.Round(storedX * scale)
            : (workArea.Width - width) / 2;
        var offsetY = settings.MonitorOffsetY is int storedY
            ? (int)Math.Round(storedY * scale)
            : (workArea.Height - height) / 2;

        var x = Math.Clamp(workArea.Left + offsetX, workArea.Left, workArea.Right - width);
        var y = Math.Clamp(workArea.Top + offsetY, workArea.Top, workArea.Bottom - height);

        var handle = new WindowInteropHelper(window).Handle;
        SetWindowPos(handle, IntPtr.Zero, x, y, width, height, SwpNoActivate | SwpNoZOrder);
    }

    internal static int FitToWorkArea(int requested, double minimumDip, uint dpi, int available)
    {
        var minimum = Math.Min((int)Math.Round(minimumDip * dpi / 96d), available);
        return Math.Clamp(requested, minimum, available);
    }

    public static void Capture(Window window, AppSettings settings)
    {
        if (window.WindowState != WindowState.Normal)
        {
            return;
        }

        var connectedDeviceNames = System.Windows.Forms.Screen.AllScreens.Select(screen => screen.DeviceName);
        if (!ShouldCapturePlacement(settings.MonitorDeviceName, connectedDeviceNames) ||
            settings.IsUsingTemporaryMonitorFallback)
        {
            return;
        }

        var restoreBounds = window.RestoreBounds;
        settings.WindowLeft = restoreBounds.Left;
        settings.WindowTop = restoreBounds.Top;
        settings.WindowWidth = restoreBounds.Width;
        settings.WindowHeight = restoreBounds.Height;

        var handle = new WindowInteropHelper(window).Handle;
        if (!GetWindowRect(handle, out var rect))
        {
            return;
        }

        var screen = System.Windows.Forms.Screen.FromHandle(handle);
        settings.MonitorDeviceName = screen.DeviceName;
        settings.MonitorOffsetX = rect.Left - screen.WorkingArea.Left;
        settings.MonitorOffsetY = rect.Top - screen.WorkingArea.Top;
        settings.WindowWidthPx = rect.Right - rect.Left;
        settings.WindowHeightPx = rect.Bottom - rect.Top;
        settings.MonitorDpi = GetDpi(screen);
    }

    public static void EnsureVisible(Window window, AppSettings settings)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (!GetWindowRect(handle, out var rect))
        {
            return;
        }

        var screens = System.Windows.Forms.Screen.AllScreens;
        var preferred = FindPreferredScreen(settings.MonitorDeviceName, screens);
        if (preferred is not null)
        {
            var alreadyOnPreferredMonitor = IsVisibleOnScreen(rect, preferred);
            settings.IsUsingTemporaryMonitorFallback = false;
            if (!alreadyOnPreferredMonitor)
            {
                RestoreToScreen(window, settings, preferred);
            }

            return;
        }

        settings.IsUsingTemporaryMonitorFallback = !string.IsNullOrWhiteSpace(settings.MonitorDeviceName);
        var visible = screens.Any(screen => IsVisibleOnScreen(rect, screen));

        if (!visible)
        {
            var fallback = System.Windows.Forms.Screen.PrimaryScreen ?? screens[0];
            RestoreToScreen(window, settings, fallback);
        }
    }

    internal static bool ShouldCapturePlacement(
        string? preferredMonitorDeviceName,
        IEnumerable<string> connectedDeviceNames) =>
        string.IsNullOrWhiteSpace(preferredMonitorDeviceName) ||
        connectedDeviceNames.Any(deviceName =>
            string.Equals(deviceName, preferredMonitorDeviceName, StringComparison.OrdinalIgnoreCase));

    private static System.Windows.Forms.Screen? FindPreferredScreen(
        string? preferredMonitorDeviceName,
        IEnumerable<System.Windows.Forms.Screen> screens) =>
        screens.FirstOrDefault(screen =>
            string.Equals(screen.DeviceName, preferredMonitorDeviceName, StringComparison.OrdinalIgnoreCase));

    private static bool IsVisibleOnScreen(NativeRect rect, System.Windows.Forms.Screen screen)
    {
        var intersection = System.Drawing.Rectangle.Intersect(
            screen.WorkingArea,
            new System.Drawing.Rectangle(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top));
        return intersection.Width >= 100 && intersection.Height >= 100;
    }

    private static uint GetDpi(System.Windows.Forms.Screen screen)
    {
        try
        {
            var point = new NativePoint(screen.Bounds.Left + 1, screen.Bounds.Top + 1);
            var monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
            return GetDpiForMonitor(monitor, MdtEffectiveDpi, out var dpiX, out _) == 0 ? dpiX : 96;
        }
        catch (DllNotFoundException)
        {
            return 96;
        }
        catch (EntryPointNotFoundException)
        {
            return 96;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativePoint(int x, int y)
    {
        public readonly int X = x;
        public readonly int Y = y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr windowHandle, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr windowHandle,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);
}
