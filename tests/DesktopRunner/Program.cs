using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopRunner;

/// <summary>
/// Runs a GUI test executable on a brand-new, non-interactive Windows desktop.
/// The user's foreground window, mouse, keyboard focus, and visible desktop
/// are left untouched. Useful for unattended integration tests.
/// </summary>
internal static class Program
{
    private const uint DESKTOP_ALL_ACCESS = 0x000F01FF;
    private const uint WAIT_OBJECT_0 = 0;
    private const uint WAIT_TIMEOUT = 0x102;
    private const uint INFINITE = 0xFFFFFFFF;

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
    private static extern IntPtr CreateDesktop(
        string lpszDesktop,
        IntPtr lpszDevice,
        IntPtr pDevmode,
        uint dwFlags,
        uint dwDesiredAccess,
        IntPtr lpsa);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseDesktop(IntPtr hDesktop);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcess(
        string? lpApplicationName,
        StringBuilder lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandles,
        uint dwCreationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFO lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);

    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Usage: DesktopRunner <timeout-seconds> <executable> [args...]");
            return 2;
        }

        var timeoutSeconds = int.Parse(args[0]);
        var executable = Path.GetFullPath(args[1]);
        var arguments = args.Skip(2).Select(QuoteArgument);
        var commandLine = new StringBuilder("\"" + executable + "\"");
        foreach (var argument in arguments)
        {
            commandLine.Append(' ').Append(argument);
        }

        var desktopName = "QingTieTest_" + Guid.NewGuid().ToString("N");
        var desktop = CreateDesktop(desktopName, IntPtr.Zero, IntPtr.Zero, 0, DESKTOP_ALL_ACCESS, IntPtr.Zero);
        if (desktop == IntPtr.Zero)
        {
            Console.Error.WriteLine("CreateDesktop failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
            return 3;
        }

        try
        {
            var startupInfo = new STARTUPINFO
            {
                cb = Marshal.SizeOf<STARTUPINFO>(),
                lpDesktop = desktopName
            };

            if (!CreateProcess(
                    null,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    false,
                    0,
                    IntPtr.Zero,
                    Path.GetDirectoryName(executable),
                    ref startupInfo,
                    out var processInfo))
            {
                Console.Error.WriteLine("CreateProcess failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                return 4;
            }

            try
            {
                var wait = WaitForSingleObject(processInfo.hProcess, (uint)timeoutSeconds * 1000);
                if (wait == WAIT_TIMEOUT)
                {
                    TerminateProcess(processInfo.hProcess, 124);
                    Console.Error.WriteLine($"Test process timed out after {timeoutSeconds}s (pid {processInfo.dwProcessId}).");
                    return 5;
                }

                if (wait != WAIT_OBJECT_0)
                {
                    Console.Error.WriteLine("WaitForSingleObject failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                    return 6;
                }

                if (GetExitCodeProcess(processInfo.hProcess, out var exitCode))
                {
                    Console.WriteLine($"Isolated process exited with code {exitCode}.");
                    return (int)exitCode;
                }

                Console.Error.WriteLine("GetExitCodeProcess failed.");
                return 7;
            }
            finally
            {
                CloseHandle(processInfo.hThread);
                CloseHandle(processInfo.hProcess);
            }
        }
        finally
        {
            CloseDesktop(desktop);
        }
    }

    private static string QuoteArgument(string argument)
    {
        if (argument.Length > 0 && argument.All(c => !char.IsWhiteSpace(c) && c != '"'))
        {
            return argument;
        }

        return "\"" + argument.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
