using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace SmokeRunner;

/// <summary>
/// Launches the final single-file EXE on a separate desktop, verifies that its
/// main window appears and that a second launch hands off and exits, then closes
/// the test process. Nothing is shown on the interactive desktop.
/// </summary>
internal static class Program
{
    private const uint DESKTOP_ALL_ACCESS = 0x000F01FF;
    private const uint WAIT_OBJECT_0 = 0;
    private const uint WAIT_TIMEOUT = 0x102;
    private const uint STILL_ACTIVE = 259;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public uint dwProcessId;
        public uint dwThreadId;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr devmode, uint flags, uint access, IntPtr attributes);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseDesktop(IntPtr desktop);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDesktopWindows(IntPtr desktop, EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(
        string? applicationName,
        StringBuilder commandLine,
        IntPtr processAttributes,
        IntPtr threadAttributes,
        bool inheritHandles,
        uint creationFlags,
        IntPtr environment,
        string? currentDirectory,
        ref STARTUPINFO startupInfo,
        out PROCESS_INFORMATION processInformation);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll")]
    private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

    [DllImport("kernel32.dll")]
    private static extern bool TerminateProcess(IntPtr process, uint exitCode);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: SmokeRunner <executable> <working-directory>");
            return 2;
        }

        var exe = Path.GetFullPath(args[0]);
        var workingDirectory = Path.GetFullPath(args[1]);
        var desktopName = "QingTieSmoke_" + Guid.NewGuid().ToString("N");
        var desktop = CreateDesktop(desktopName, IntPtr.Zero, IntPtr.Zero, 0, DESKTOP_ALL_ACCESS, IntPtr.Zero);
        if (desktop == IntPtr.Zero)
        {
            Console.Error.WriteLine("CreateDesktop failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
            return 3;
        }

        PROCESS_INFORMATION first = default;
        PROCESS_INFORMATION second = default;
        try
        {
            first = Launch(exe, workingDirectory, desktopName, "");
            if (first.hProcess == IntPtr.Zero)
            {
                return 4;
            }

            var windowFound = false;
            string foundTitle = "";
            for (var attempt = 0; attempt < 40 && !windowFound; attempt++)
            {
                if (WaitForSingleObject(first.hProcess, 0) == WAIT_OBJECT_0)
                {
                    GetExitCodeProcess(first.hProcess, out var earlyExit);
                    Console.Error.WriteLine($"First instance exited too early (code {earlyExit}).");
                    return 5;
                }

                EnumDesktopWindows(desktop, (hwnd, _) =>
                {
                    GetWindowThreadProcessId(hwnd, out var pid);
                    if (pid != first.dwProcessId || !IsWindowVisible(hwnd))
                    {
                        return true;
                    }

                    var title = new StringBuilder(256);
                    GetWindowText(hwnd, title, title.Capacity);
                    if (title.ToString() == "轻贴")
                    {
                        windowFound = true;
                        foundTitle = title.ToString();
                        return false;
                    }

                    return true;
                }, IntPtr.Zero);

                if (!windowFound)
                {
                    Thread.Sleep(150);
                }
            }

            Console.WriteLine(windowFound
                ? $"Main window appeared on isolated desktop: '{foundTitle}' (pid {first.dwProcessId})."
                : "Main window was not found within the timeout.");
            if (!windowFound)
            {
                return 6;
            }

            var start = DateTime.UtcNow;
            second = Launch(exe, workingDirectory, desktopName, "--minimized");
            if (second.hProcess == IntPtr.Zero)
            {
                return 7;
            }

            var secondWait = WaitForSingleObject(second.hProcess, 5000);
            if (secondWait != WAIT_OBJECT_0)
            {
                Console.Error.WriteLine("Second instance did not hand off and exit.");
                return 8;
            }

            GetExitCodeProcess(second.hProcess, out var secondExit);
            Console.WriteLine($"Second instance exited after hand-off with code {secondExit} in {(DateTime.UtcNow - start).TotalMilliseconds:0} ms.");
            if (secondExit != 0)
            {
                return 9;
            }

            if (WaitForSingleObject(first.hProcess, 0) == WAIT_OBJECT_0)
            {
                Console.Error.WriteLine("First instance exited unexpectedly after the second launch.");
                return 10;
            }

            Console.WriteLine("Final EXE smoke test passed.");
            return 0;
        }
        finally
        {
            if (first.hProcess != IntPtr.Zero)
            {
                TerminateProcess(first.hProcess, 1);
                WaitForSingleObject(first.hProcess, 2000);
                CloseHandle(first.hThread);
                CloseHandle(first.hProcess);
            }

            if (second.hProcess != IntPtr.Zero)
            {
                TerminateProcess(second.hProcess, 1);
                WaitForSingleObject(second.hProcess, 2000);
                CloseHandle(second.hThread);
                CloseHandle(second.hProcess);
            }

            CloseDesktop(desktop);
        }
    }

    private static PROCESS_INFORMATION Launch(string exe, string workingDirectory, string desktop, string arguments)
    {
        var startupInfo = new STARTUPINFO
        {
            cb = Marshal.SizeOf<STARTUPINFO>(),
            lpDesktop = desktop
        };
        var commandLine = new StringBuilder("\"" + exe + "\" " + arguments);
        if (!CreateProcess(
                null,
                commandLine,
                IntPtr.Zero,
                IntPtr.Zero,
                false,
                0,
                IntPtr.Zero,
                workingDirectory,
                ref startupInfo,
                out var info))
        {
            Console.Error.WriteLine("CreateProcess failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
            return default;
        }

        return info;
    }
}
