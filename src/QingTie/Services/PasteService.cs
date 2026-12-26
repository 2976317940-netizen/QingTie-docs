using QingTie.Models;

namespace QingTie.Services;

public readonly record struct PasteOutcome(bool Copied, bool PasteSent, string? Message);

public static class PasteService
{
    public static bool TryCopyToClipboard(string text, out string? error)
    {
        error = null;
        if (string.IsNullOrEmpty(text))
        {
            error = "内容为空，无法复制。";
            return false;
        }

        if (!NativeMethods.TrySetClipboardText(text))
        {
            error = "剪贴板正被其他程序占用，请稍后再试。";
            return false;
        }

        return true;
    }

    public static async Task<PasteOutcome> CopyAndPasteAsync(IntPtr targetWindow, string text)
    {
        if (!TryCopyToClipboard(text, out var copyError))
        {
            return new PasteOutcome(false, false, copyError);
        }

        if (!NativeMethods.RestoreForegroundWindow(targetWindow))
        {
            await Task.Delay(50);
            NativeMethods.RestoreForegroundWindow(targetWindow);
            await Task.Delay(80);
        }
        else
        {
            await Task.Delay(70);
        }

        if (NativeMethods.GetForegroundWindow() != targetWindow)
        {
            return new PasteOutcome(true, false,
                "内容已复制到剪贴板，但无法切回原来的输入窗口。请回到该窗口按 Ctrl+V 粘贴。");
        }

        if (!NativeMethods.SendCtrlV())
        {
            return new PasteOutcome(true, false,
                "内容已复制到剪贴板，但自动粘贴没有成功。请按 Ctrl+V 手动粘贴。");
        }

        return new PasteOutcome(true, true, null);
    }
}
