using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;

namespace HaruCalendar.Services;

internal sealed class WindowModeService : IDisposable
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x00000020L;
    private const long WsExToolWindow = 0x00000080L;
    private const int WmHotkey = 0x0312;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmDisplayChange = 0x007E;
    private const int WmSettingChange = 0x001A;
    private const int WmTimeChange = 0x001E;
    private const int WmPowerBroadcast = 0x0218;
    private const int PbtApmResumeAutomatic = 0x0012;
    private const int WmDpiChanged = 0x02E0;
    private const int WmSize = 0x0005;
    private const int WmWindowPosChanged = 0x0047;
    private const int SizeMinimized = 1;
    private const int WhMouseLowLevel = 14;
    private const double InteractiveTopBarHeight = 50;
    private const int HotkeyId = 0x5647;
    private int _activeHotkeyId;
    private KeyGesture? _activeGesture;
    private const uint GaRoot = 2;
    private const uint GwHwndNext = 2;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private static readonly IntPtr HwndBottom = new(1);
    private static readonly IntPtr HwndNotTopmost = new(-2);

    private readonly Window _window;
    private readonly IntPtr _handle;
    private readonly HwndSource _source;
    private readonly Action _enterInteractionMode;
    private readonly Action<System.Windows.Point> _desktopDoubleClick;
    private readonly Action _shellOrDisplayChanged;
    private readonly Action? _shellRestarted;
    private readonly Action _processShellRefresh;
    private readonly LowLevelMouseProc _mouseProc;
    private readonly uint _taskbarCreatedMessage;
    private IntPtr _mouseHook;
    private long _lastClickTick;
    private NativePoint _lastClickPoint;
    private bool _clickThrough;
    private bool _desktopMode;
    private bool _desktopModeInitialized;
    private NativeRect _windowRect;
    private int _topBarHeightPixels;
    private bool _hasWindowGeometry;
    private bool _shellRefreshPending;
    private bool _shellRestartPending;
    private bool _windowIsTransparent;
    private bool _suppressNextMouseUp;
    private bool _disposed;

    public WindowModeService(
        Window window,
        Action enterInteractionMode,
        Action<System.Windows.Point> desktopDoubleClick,
        Action shellOrDisplayChanged,
        Action? shellRestarted = null)
    {
        _window = window;
        _handle = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(_handle)
            ?? throw new InvalidOperationException("VEGA 창 핸들을 가져오지 못했습니다.");
        _enterInteractionMode = enterInteractionMode;
        _desktopDoubleClick = desktopDoubleClick;
        _shellOrDisplayChanged = shellOrDisplayChanged;
        _shellRestarted = shellRestarted;
        _processShellRefresh = ProcessShellOrDisplayRefresh;
        _mouseProc = MouseHookProc;
        _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
        _source.AddHook(WndProc);
        RefreshWindowGeometry(refreshDpi: true);
    }

    public bool TrySetActivationShortcut(KeyGesture gesture)
    {
        if (_activeGesture?.Key == gesture.Key && _activeGesture.Modifiers == gesture.Modifiers) return true;

        // Register under a spare ID first so a conflict leaves the working shortcut available.
        var nextId = _activeHotkeyId == HotkeyId ? HotkeyId + 1 : HotkeyId;
        if (!RegisterHotKey(_handle, nextId, (uint)gesture.Modifiers, (uint)KeyInterop.VirtualKeyFromKey(gesture.Key)))
            return false;
        if (_activeHotkeyId != 0) UnregisterHotKey(_handle, _activeHotkeyId);
        _activeHotkeyId = nextId;
        _activeGesture = gesture;
        return true;
    }

    public void SetDesktopMode(bool enabled)
    {
        if (_desktopModeInitialized && _desktopMode == enabled)
        {
            return;
        }

        _desktopMode = enabled;
        _desktopModeInitialized = true;
        var extendedStyle = GetWindowLongPointer(_handle, GwlExStyle).ToInt64();
        extendedStyle = enabled
            ? extendedStyle | WsExToolWindow
            : extendedStyle & ~WsExToolWindow;
        SetWindowLongPointer(_handle, GwlExStyle, new IntPtr(extendedStyle));
        SetWindowPos(
            _handle,
            enabled ? HwndBottom : HwndNotTopmost,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoActivate | SwpFrameChanged);
    }

    public void RefreshDesktopPosition()
    {
        if (_desktopMode)
        {
            SetWindowPos(
                _handle,
                HwndBottom,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoActivate);
        }
    }

    public void SetClickThrough(bool enabled)
    {
        if (_clickThrough == enabled)
        {
            return;
        }

        _clickThrough = enabled;

        if (enabled)
        {
            InstallMouseHook();
            if (GetCursorPos(out var cursor))
            {
                UpdateTransparencyForPoint(cursor);
            }
            else
            {
                ApplyWindowTransparency(true);
            }

            // Interaction mode can temporarily raise the same desktop-mode
            // HWND. Restore its bottom position when returning to idle.
            RefreshDesktopPosition();
        }
        else
        {
            RemoveMouseHook();
            ApplyWindowTransparency(false);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        RemoveMouseHook();
        if (_activeHotkeyId != 0) UnregisterHotKey(_handle, _activeHotkeyId);
        _source.RemoveHook(WndProc);
    }

    private void InstallMouseHook()
    {
        if (_mouseHook != IntPtr.Zero)
        {
            return;
        }

        using var currentProcess = Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        var moduleHandle = currentModule is null ? IntPtr.Zero : GetModuleHandle(currentModule.ModuleName);
        _mouseHook = SetWindowsHookEx(WhMouseLowLevel, _mouseProc, moduleHandle, 0);
    }

    private void RemoveMouseHook()
    {
        if (_mouseHook == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(_mouseHook);
        _mouseHook = IntPtr.Zero;
        _lastClickTick = 0;
        _suppressNextMouseUp = false;
    }

    private IntPtr MouseHookProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && _clickThrough)
        {
            var message = wParam.ToInt32();
            if (message is not (WmMouseMove or WmLButtonDown or WmLButtonUp))
            {
                return CallNextHookEx(_mouseHook, code, wParam, lParam);
            }

            if (message == WmLButtonUp)
            {
                if (_suppressNextMouseUp)
                {
                    _suppressNextMouseUp = false;
                    return new IntPtr(1);
                }

                return CallNextHookEx(_mouseHook, code, wParam, lParam);
            }

            // POINT is the first member of MSLLHOOKSTRUCT. Read only those two
            // integers so pointer movement does not box/marshal a native struct.
            var point = new NativePoint
            {
                X = Marshal.ReadInt32(lParam),
                Y = Marshal.ReadInt32(lParam, sizeof(int))
            };
            if (message == WmMouseMove)
            {
                UpdateTransparencyForPoint(point);
            }
            else
            {
                UpdateTransparencyForPoint(point);
                if (!IsCalendarBodyPoint(point))
                {
                    _lastClickTick = 0;
                    return CallNextHookEx(_mouseHook, code, wParam, lParam);
                }

                if (!IsDesktopTargetAtPoint(point))
                {
                    _lastClickTick = 0;
                    _suppressNextMouseUp = false;
                    return CallNextHookEx(_mouseHook, code, wParam, lParam);
                }

                var now = Environment.TickCount64;
                var doubleClickSize = System.Windows.Forms.SystemInformation.DoubleClickSize;
                var isDoubleClick = _lastClickTick > 0 &&
                                    now - _lastClickTick <= GetDoubleClickTime() &&
                                    Math.Abs(point.X - _lastClickPoint.X) <= doubleClickSize.Width / 2 &&
                                    Math.Abs(point.Y - _lastClickPoint.Y) <= doubleClickSize.Height / 2;

                _lastClickTick = isDoubleClick ? 0 : now;
                _lastClickPoint = point;
                if (isDoubleClick)
                {
                    _suppressNextMouseUp = true;
                    var screenPoint = new System.Windows.Point(point.X, point.Y);
                    _window.Dispatcher.BeginInvoke(() =>
                    {
                        if (!_disposed) _desktopDoubleClick(screenPoint);
                    });
                    return new IntPtr(1);
                }
            }
        }

        return CallNextHookEx(_mouseHook, code, wParam, lParam);
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmWindowPosChanged)
        {
            RefreshWindowGeometry();
        }
        else if (message is WmDpiChanged or WmDisplayChange)
        {
            RefreshWindowGeometry(refreshDpi: true);
        }

        if (message == WmHotkey && _activeHotkeyId != 0 && wParam.ToInt32() == _activeHotkeyId)
        {
            _enterInteractionMode();
            handled = true;
            return IntPtr.Zero;
        }

        if (message == _taskbarCreatedMessage ||
            message is WmDisplayChange or WmSettingChange or WmDpiChanged or WmTimeChange ||
            (message == WmPowerBroadcast && wParam.ToInt32() == PbtApmResumeAutomatic))
        {
            QueueShellOrDisplayRefresh(message == _taskbarCreatedMessage);
        }

        if (message == WmSize && wParam.ToInt32() == SizeMinimized && _desktopMode)
        {
            _window.Dispatcher.BeginInvoke(() =>
            {
                if (!_disposed && _desktopMode && _window.WindowState == WindowState.Minimized)
                {
                    _window.WindowState = WindowState.Normal;
                    RefreshDesktopPosition();
                }
            });
        }

        return IntPtr.Zero;
    }

    private void QueueShellOrDisplayRefresh(bool shellRestarted)
    {
        _shellRestartPending |= shellRestarted;
        if (_shellRefreshPending)
        {
            return;
        }

        _shellRefreshPending = true;
        _window.Dispatcher.BeginInvoke(DispatcherPriority.Background, _processShellRefresh);
    }

    private void ProcessShellOrDisplayRefresh()
    {
        _shellRefreshPending = false;
        var refreshTrayIcon = _shellRestartPending;
        _shellRestartPending = false;
        if (_disposed)
        {
            return;
        }

        _shellOrDisplayChanged();
        RefreshWindowGeometry(refreshDpi: true);
        RefreshDesktopPosition();
        if (refreshTrayIcon)
        {
            _shellRestarted?.Invoke();
        }
    }

    private void RefreshWindowGeometry(bool refreshDpi = false)
    {
        var previousRect = _windowRect;
        var previouslyHadGeometry = _hasWindowGeometry;
        var previousTopBarHeightPixels = _topBarHeightPixels;
        _hasWindowGeometry = GetWindowRect(_handle, out _windowRect);
        if (refreshDpi || _topBarHeightPixels == 0)
        {
            var dpi = GetDpiForWindow(_handle);
            _topBarHeightPixels = (int)Math.Ceiling(InteractiveTopBarHeight * (dpi == 0 ? 1 : dpi / 96d));
        }

        // A monitor change can move the window beneath a stationary cursor.
        // Z-order-only changes leave this geometry unchanged and do no work.
        if (_clickThrough && _hasWindowGeometry &&
            (!previouslyHadGeometry ||
             previousRect.Left != _windowRect.Left || previousRect.Top != _windowRect.Top ||
             previousRect.Right != _windowRect.Right || previousRect.Bottom != _windowRect.Bottom ||
             previousTopBarHeightPixels != _topBarHeightPixels) &&
            GetCursorPos(out var cursor))
        {
            ApplyWindowTransparency(!IsInteractiveTopBarPoint(cursor.X, cursor.Y));
        }
    }

    private bool IsInteractiveTopBarPoint(int screenX, int screenY) =>
        _hasWindowGeometry &&
        screenX >= _windowRect.Left && screenX < _windowRect.Right &&
        screenY >= _windowRect.Top && screenY < _windowRect.Top + _topBarHeightPixels;

    private bool IsCalendarBodyPoint(NativePoint point) =>
        _hasWindowGeometry &&
        point.X >= _windowRect.Left && point.X < _windowRect.Right &&
        point.Y >= _windowRect.Top && point.Y < _windowRect.Bottom &&
        !IsInteractiveTopBarPoint(point.X, point.Y);

    private bool IsDesktopTargetAtPoint(NativePoint point)
    {
        var target = WindowFromPoint(point);
        var root = target == IntPtr.Zero ? IntPtr.Zero : GetAncestor(target, GaRoot);

        if (root == _handle || root == IntPtr.Zero)
        {
            root = FindWindowBelowAtPoint(point);
        }

        if (root == IntPtr.Zero)
        {
            return false;
        }

        if (root == GetShellWindow())
        {
            return true;
        }

        return IsDesktopHostClassName(GetWindowClassName(root));
    }

    private IntPtr FindWindowBelowAtPoint(NativePoint point)
    {
        var candidate = GetWindow(_handle, GwHwndNext);
        for (var index = 0; candidate != IntPtr.Zero && index < 256; index++)
        {
            if (IsWindowVisible(candidate) &&
                GetWindowRect(candidate, out var rect) &&
                point.X >= rect.Left && point.X < rect.Right &&
                point.Y >= rect.Top && point.Y < rect.Bottom)
            {
                return GetAncestor(candidate, GaRoot);
            }

            candidate = GetWindow(candidate, GwHwndNext);
        }

        return IntPtr.Zero;
    }

    internal static bool IsDesktopHostClassName(string className) =>
        string.Equals(className, "Progman", StringComparison.Ordinal) ||
        string.Equals(className, "WorkerW", StringComparison.Ordinal);

    private static string GetWindowClassName(IntPtr windowHandle)
    {
        var builder = new StringBuilder(256);
        return GetClassName(windowHandle, builder, builder.Capacity) > 0
            ? builder.ToString()
            : string.Empty;
    }

    private void UpdateTransparencyForPoint(NativePoint point)
    {
        if (!_hasWindowGeometry)
        {
            RefreshWindowGeometry();
            if (!_hasWindowGeometry)
            {
                return;
            }
        }

        ApplyWindowTransparency(!IsInteractiveTopBarPoint(point.X, point.Y));
    }

    private void ApplyWindowTransparency(bool transparent)
    {
        if (_windowIsTransparent == transparent)
        {
            return;
        }

        var extendedStyle = GetWindowLongPointer(_handle, GwlExStyle).ToInt64();
        extendedStyle = transparent
            ? extendedStyle | WsExTransparent
            : extendedStyle & ~WsExTransparent;
        SetWindowLongPointer(_handle, GwlExStyle, new IntPtr(extendedStyle));
        SetWindowPos(
            _handle,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        _windowIsTransparent = transparent;
    }

    private static IntPtr GetWindowLongPointer(IntPtr windowHandle, int index) =>
        IntPtr.Size == 8
            ? GetWindowLongPtr64(windowHandle, index)
            : new IntPtr(GetWindowLong32(windowHandle, index));

    private static IntPtr SetWindowLongPointer(IntPtr windowHandle, int index, IntPtr newValue) =>
        IntPtr.Size == 8
            ? SetWindowLongPtr64(windowHandle, index, newValue)
            : new IntPtr(SetWindowLong32(windowHandle, index, newValue.ToInt32()));

    private delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr windowHandle, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr windowHandle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr windowHandle, int index, int newValue);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr windowHandle, int index, IntPtr newValue);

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

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr windowHandle, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr windowHandle, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr windowHandle, uint command);

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr windowHandle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr windowHandle, StringBuilder className, int maximumCount);

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr windowHandle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string message);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowsHookEx(int hookId, LowLevelMouseProc hookProc, IntPtr moduleHandle, uint threadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hookHandle, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr windowHandle, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr windowHandle, int id);
}
