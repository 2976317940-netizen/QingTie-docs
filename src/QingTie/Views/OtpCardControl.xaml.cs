using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using QingTie.Services;

namespace QingTie.Views;

public enum OtpDismissKind
{
    Copied,
    Pasted,
    Closed
}

public partial class OtpCardControl : UserControl
{
    private readonly PhoneOtp _otp;
    private readonly IntPtr _targetWindow;
    private readonly TimeSpan _lifetime;
    private readonly DateTime _expiresAtUtc;
    private readonly DispatcherTimer _timer;
    private bool _handlingAction;
    private bool _finished;

    public event Action<OtpCardControl, OtpDismissKind>? Dismissed;
    public event Action<OtpCardControl>? Expired;

    public string SourceName => _otp.Sender;
    public IntPtr TargetWindow => _targetWindow;

    public OtpCardControl(PhoneOtp otp, IntPtr targetWindow, string channelLabel, string sourcePrefix)
    {
        InitializeComponent();
        _otp = otp;
        _targetWindow = targetWindow;
        _lifetime = TimeSpan.FromSeconds(OtpValidityParser.NormalizeIncoming(otp.ValidForSeconds));
        _expiresAtUtc = DateTime.UtcNow.Add(_lifetime);
        CodeText.Text = otp.Code;
        ChannelLabelText.Text = channelLabel;
        SourceText.Text = string.IsNullOrWhiteSpace(otp.Sender)
            ? $"来自{channelLabel}"
            : $"{sourcePrefix}{otp.Sender}";
        var canPaste = targetWindow != IntPtr.Zero && NativeMethods.IsWindow(targetWindow);
        PasteButton.IsEnabled = canPaste;
        PasteButton.ToolTip = canPaste
            ? "复制验证码，并粘贴到收到验证码时所在的输入窗口"
            : "未检测到刚才的输入窗口，请先用「仅复制」";

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateCountdown();
        _timer.Start();
        UpdateCountdown();
        Loaded += (_, _) => UpdateCountdown();
    }

    public void SetJoinedTop(bool joined)
    {
        CardBorder.CornerRadius = joined ? new CornerRadius(0, 0, 22, 22) : new CornerRadius(22);
    }

    public void StopTimer()
    {
        _timer.Stop();
    }

    public void RefreshCountdown()
    {
        if (!_finished)
        {
            UpdateCountdown();
        }
    }

    private void UpdateCountdown()
    {
        if (_finished)
        {
            return;
        }

        var remaining = _expiresAtUtc - DateTime.UtcNow;
        if (remaining > TimeSpan.Zero)
        {
            var seconds = (int)Math.Ceiling(remaining.TotalSeconds);
            CountdownText.Text = $"{seconds / 60}:{seconds % 60:00} 内有效";
            ProgressFill.Width = Math.Max(0, ProgressTrack.ActualWidth *
                Math.Clamp(remaining.TotalSeconds / _lifetime.TotalSeconds, 0, 1));
            return;
        }

        _timer.Stop();
        _finished = true;
        Expired?.Invoke(this);
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_handlingAction || _finished)
        {
            return;
        }

        ErrorText.Visibility = Visibility.Collapsed;
        if (PasteService.TryCopyToClipboard(_otp.Code, out var error))
        {
            Finish(OtpDismissKind.Copied);
            return;
        }

        ShowError(error ?? "复制失败，请稍后再试。");
    }

    private async void PasteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_handlingAction || _finished || _targetWindow == IntPtr.Zero ||
            !NativeMethods.IsWindow(_targetWindow))
        {
            return;
        }

        _handlingAction = true;
        SetButtonsEnabled(false);
        ErrorText.Visibility = Visibility.Collapsed;
        try
        {
            var outcome = await PasteService.CopyAndPasteAsync(_targetWindow, _otp.Code);
            if (outcome.PasteSent)
            {
                Finish(OtpDismissKind.Pasted);
                return;
            }

            ShowError(outcome.Message ?? (outcome.Copied
                ? "验证码已复制，但未能自动粘贴。请回到原窗口按 Ctrl+V。"
                : "复制失败，请稍后再试。"));
        }
        finally
        {
            if (!_finished)
            {
                _handlingAction = false;
                SetButtonsEnabled(true);
            }
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_finished)
        {
            return;
        }

        Finish(OtpDismissKind.Closed);
    }

    private void Finish(OtpDismissKind kind)
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        _timer.Stop();
        Dismissed?.Invoke(this, kind);
    }

    private void SetButtonsEnabled(bool enabled)
    {
        CopyButton.IsEnabled = enabled;
        PasteButton.IsEnabled = enabled &&
            _targetWindow != IntPtr.Zero && NativeMethods.IsWindow(_targetWindow);
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
