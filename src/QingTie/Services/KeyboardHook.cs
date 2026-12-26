using System.Runtime.InteropServices;

namespace QingTie.Services;

public sealed class KeyboardHook : IDisposable
{
    private readonly DoubleTapDetector _detector;
    private readonly NativeMethods.LowLevelKeyboardProc _callback;
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;
    private IntPtr _hookHandle;
    private bool _enabled;
    private bool _disposed;

    public KeyboardHook(int triggerVirtualKey, int thresholdMs)
    {
        _detector = new DoubleTapDetector(triggerVirtualKey, thresholdMs);
        _callback = HookCallback;
    }

    public event Action? DoubleTapped;
    public bool IsInstalled => _hookHandle != IntPtr.Zero;
    public int LastError { get; private set; }
    internal bool AcceptInjectedInput { get; set; }
    internal bool SuppressWhenOwnProcessForeground { get; set; } = true;

    public bool Install()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            return true;
        }

        _hookHandle = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL,
            _callback,
            NativeMethods.GetModuleHandle(null),
            0);

        LastError = Marshal.GetLastWin32Error();
        return _hookHandle != IntPtr.Zero;
    }

    public void Configure(int triggerVirtualKey, int thresholdMs)
    {
        _detector.Configure(triggerVirtualKey, thresholdMs);
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        _detector.Reset();
    }

    private bool ForegroundIsOwnProcess()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        return processId == _ownProcessId;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                var injected = (data.flags & (NativeMethods.LLKHF_INJECTED | NativeMethods.LLKHF_LOWER_IL_INJECTED)) != 0;

                var message = wParam.ToInt32();
                var isDown = message is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN;
                var isUp = message is NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP;
                if (!isDown && !isUp)
                {
                    return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                }

                // Never react while a QingTie window is focused, so its own text boxes
                // keep behaving like ordinary text boxes.
                if (!_enabled ||
                    (injected && !AcceptInjectedInput) ||
                    (SuppressWhenOwnProcessForeground && ForegroundIsOwnProcess()))
                {
                    _detector.Reset();
                    return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
                }

                var now = Environment.TickCount64;
                var decision = isDown
                    ? _detector.OnKeyDown((int)data.vkCode, injected: false, now)
                    : _detector.OnKeyUp((int)data.vkCode, injected: false, now);

                if (decision == TapDecision.Trigger)
                {
                    DoubleTapped?.Invoke();
                    return (IntPtr)1;
                }

                if (decision == TapDecision.Swallow)
                {
                    return (IntPtr)1;
                }
            }
            catch
            {
                // An exception must never escape a low-level hook callback.
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _enabled = false;
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }

        GC.KeepAlive(_callback);
    }
}
