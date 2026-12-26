using System.Runtime.InteropServices;
using System.Threading;
using QingTie.Models;

namespace QingTie.Services;

/// <summary>
/// Optional global mouse trigger: double-click the middle button or either
/// side button (X1/X2). Candidate clicks are held briefly so enabling the
/// trigger never also navigates/opens a link on the first click; an ordinary
/// single click is replayed after the double-click window expires.
/// </summary>
public sealed class MouseTriggerHook : IDisposable
{
    public const int ButtonMiddle = 3;
    public const int ButtonX1 = 4;
    public const int ButtonX2 = 5;

    private readonly NativeMethods.LowLevelMouseProc _callback;
    private readonly object _gate = new();
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;
    private IntPtr _hookHandle;
    private bool _enabled;
    private bool _disposed;
    private string _trigger = MouseTriggers.Middle;
    private int _thresholdMs = 360;
    private PendingClick? _pending;
    private Timer? _timer;
    private int _generation;
    private int _suppressUpButton;

    public MouseTriggerHook()
    {
        _callback = HookCallback;
    }

    public event Action? DoubleTapped;
    public bool IsInstalled => _hookHandle != IntPtr.Zero;
    public int LastError { get; private set; }

    internal bool SuppressWhenOwnProcessForeground { get; set; } = true;
    internal Action<int, NativeMethods.POINT>? ReplayOverride { get; set; }
    internal bool UseTimers { get; set; } = true;

    public bool Install()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            return true;
        }

        _hookHandle = NativeMethods.SetWindowsHookExMouse(
            NativeMethods.WH_MOUSE_LL,
            _callback,
            NativeMethods.GetModuleHandle(null),
            0);

        LastError = Marshal.GetLastWin32Error();
        return _hookHandle != IntPtr.Zero;
    }

    public void Configure(string? mouseTrigger, int thresholdMs)
    {
        lock (_gate)
        {
            _trigger = MouseTriggers.Normalize(mouseTrigger);
            _thresholdMs = Math.Clamp(thresholdMs, 100, 2000);
            CancelPendingLocked();
        }
    }

    public void SetEnabled(bool enabled)
    {
        lock (_gate)
        {
            _enabled = enabled;
            CancelPendingLocked();
        }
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

    private static int GetButton(int message, uint mouseData)
    {
        if (message is NativeMethods.WM_MBUTTONDOWN or NativeMethods.WM_MBUTTONUP)
        {
            return ButtonMiddle;
        }

        if (message is NativeMethods.WM_XBUTTONDOWN or NativeMethods.WM_XBUTTONUP)
        {
            return ((mouseData >> 16) & 0xFFFF) == 2 ? ButtonX2 : ButtonX1;
        }

        return 0;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        try
        {
            var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
            if ((data.flags & (NativeMethods.LLMHF_INJECTED | NativeMethods.LLMHF_LOWER_IL_INJECTED)) != 0)
            {
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
            }

            var message = wParam.ToInt32();
            var button = GetButton(message, data.mouseData);
            var isDown = message is NativeMethods.WM_MBUTTONDOWN or NativeMethods.WM_XBUTTONDOWN;
            var isUp = message is NativeMethods.WM_MBUTTONUP or NativeMethods.WM_XBUTTONUP;
            var swallow = false;
            var trigger = false;
            PendingClick? replayNow = null;

            lock (_gate)
            {
                if (_suppressUpButton != 0 && isUp && button == _suppressUpButton)
                {
                    _suppressUpButton = 0;
                    swallow = true;
                }
                else if (!_enabled ||
                         (SuppressWhenOwnProcessForeground && ForegroundIsOwnProcess()))
                {
                    CancelPendingLocked();
                }
                else if (button == 0)
                {
                    if (message is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or
                        NativeMethods.WM_LBUTTONUP or NativeMethods.WM_RBUTTONUP or
                        NativeMethods.WM_MOUSEWHEEL or NativeMethods.WM_MOUSEHWHEEL)
                    {
                        CancelPendingLocked();
                    }
                }
                else
                {
                    var isTarget = _trigger == MouseTriggers.Middle
                        ? button == ButtonMiddle
                        : button is ButtonX1 or ButtonX2;

                    if (!isTarget)
                    {
                        if (isDown)
                        {
                            CancelPendingLocked();
                        }
                    }
                    else if (isDown)
                    {
                        var now = Environment.TickCount64;
                        if (_pending is { IsDown: true } alreadyDown && alreadyDown.Button == button)
                        {
                            swallow = true;
                        }
                        else if (_pending is { IsDown: false } awaiting &&
                                 awaiting.Button == button &&
                                 now - awaiting.StartedAt <= _thresholdMs)
                        {
                            CancelPendingLocked();
                            _suppressUpButton = button;
                            swallow = true;
                            trigger = true;
                        }
                        else
                        {
                            CancelPendingLocked();
                            _pending = new PendingClick
                            {
                                Button = button,
                                Point = data.pt,
                                StartedAt = now,
                                ForegroundWindow = NativeMethods.GetForegroundWindow(),
                                IsDown = true
                            };
                            if (UseTimers)
                            {
                                ScheduleLocked();
                            }

                            swallow = true;
                        }
                    }
                    else if (isUp && _pending is not null && _pending.Button == button)
                    {
                        if (!_pending.IsDown)
                        {
                            swallow = true;
                        }
                        else
                        {
                            _pending.IsDown = false;
                            swallow = true;
                            if (_pending.Expired)
                            {
                                replayNow = _pending;
                                CancelPendingLocked();
                            }
                        }
                    }
                }
            }

            if (replayNow is not null)
            {
                TryReplay(replayNow);
            }

            if (trigger)
            {
                DoubleTapped?.Invoke();
            }

            if (swallow || trigger)
            {
                return (IntPtr)1;
            }
        }
        catch
        {
            // An exception must never escape a low-level hook callback.
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private void ScheduleLocked()
    {
        _timer?.Dispose();
        var generation = ++_generation;
        _timer = new Timer(_ => OnTimer(generation), null, _thresholdMs, Timeout.Infinite);
    }

    private void OnTimer(int generation)
    {
        PendingClick? replay = null;
        lock (_gate)
        {
            if (generation != _generation || _pending is null)
            {
                return;
            }

            _timer?.Dispose();
            _timer = null;

            if (_pending.IsDown)
            {
                // The button is being held. Replay only after it is released.
                _pending.Expired = true;
                return;
            }

            replay = _pending;
            CancelPendingLocked();
        }

        if (replay is not null)
        {
            TryReplay(replay);
        }
    }

    private void CancelPendingLocked()
    {
        _generation++;
        _timer?.Dispose();
        _timer = null;
        _pending = null;
    }

    private void TryReplay(PendingClick pending)
    {
        if (ReplayOverride is not null)
        {
            ReplayOverride(pending.Button, pending.Point);
            return;
        }

        if (NativeMethods.GetForegroundWindow() != pending.ForegroundWindow ||
            !NativeMethods.GetCursorPos(out var current))
        {
            return;
        }

        // If the pointer moved away, the user has started another action;
        // never replay a delayed click at a different location.
        if (Math.Abs(current.X - pending.Point.X) > 8 || Math.Abs(current.Y - pending.Point.Y) > 8)
        {
            return;
        }

        NativeMethods.SendMouseClick(pending.Button);
    }

    internal void ExpirePendingForTest()
    {
        PendingClick? replay = null;
        lock (_gate)
        {
            if (_pending is null || _pending.IsDown)
            {
                return;
            }

            replay = _pending;
            CancelPendingLocked();
        }

        if (replay is not null)
        {
            TryReplay(replay);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_gate)
        {
            _enabled = false;
            _suppressUpButton = 0;
            CancelPendingLocked();
        }

        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }

        GC.KeepAlive(_callback);
    }

    private sealed class PendingClick
    {
        public int Button { get; init; }
        public NativeMethods.POINT Point { get; init; }
        public long StartedAt { get; init; }
        public IntPtr ForegroundWindow { get; init; }
        public bool IsDown { get; set; }
        public bool Expired { get; set; }
    }
}
