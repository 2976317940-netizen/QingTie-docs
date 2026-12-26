using Microsoft.Win32;

namespace QingTie.Services;

public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "QingTie";

    public static void SetEnabled(bool enabled)
    {
        using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                           ?? throw new InvalidOperationException("无法打开当前用户的开机启动设置。");
        if (!enabled)
        {
            runKey.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new InvalidOperationException("无法确定轻贴的程序位置。");
        }

        runKey.SetValue(ValueName, $"\"{executable}\" --minimized", RegistryValueKind.String);
    }
}
