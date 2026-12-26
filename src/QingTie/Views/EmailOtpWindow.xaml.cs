using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace QingTie.Views;

public partial class EmailOtpWindow : Window
{
    private readonly DispatcherTimer _statusTimer;

    public EmailOtpWindow()
    {
        InitializeComponent();
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _statusTimer.Tick += (_, _) => RefreshStatus();
    }

    private void EmailOtpWindow_Loaded(object sender, RoutedEventArgs e)
    {
        AddressBox.Text = App.Instance.Settings.EmailOtpAddress;
        RefreshStatus();
        _statusTimer.Start();
        if (string.IsNullOrWhiteSpace(AddressBox.Text))
        {
            AddressBox.Focus();
        }
    }

    private void EmailOtpWindow_Closed(object? sender, EventArgs e)
    {
        _statusTimer.Stop();
    }

    private void RefreshStatus()
    {
        var app = App.Instance;
        var service = app.EmailOtp;
        var enabled = app.Settings.EmailOtpEnabled && service is not null && service.IsRunning;
        var accent = (Brush)FindResource("AccentBrush");
        var accentSoft = (Brush)FindResource("AccentSoftBrush");
        var idle = (Brush)FindResource("LineBrush");
        var muted = (Brush)FindResource("MutedBrush");

        StatusDot.Fill = enabled ? accent : muted;
        StatusPill.Background = enabled ? accentSoft : idle;
        DisableButton.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        EnableButton.Content = enabled ? "更新并重新连接" : "开启邮箱验证码接力";

        if (!enabled)
        {
            StatusText.Text = "尚未开启";
            ConnectionText.Text = "尚未开启";
            return;
        }

        if (!string.IsNullOrWhiteSpace(service!.LastError))
        {
            StatusText.Text = "已开启 · 自动重试中";
            ConnectionText.Text = "邮箱连接异常，稍后自动重试";
            ShowError(service.LastError);
            return;
        }

        if (service.LastCheckedUtc is null)
        {
            StatusText.Text = "已开启 · 正在连接";
            ConnectionText.Text = "正在连接 QQ 邮箱…";
            ErrorText.Visibility = Visibility.Collapsed;
            return;
        }

        var checkedAt = service.LastCheckedUtc.Value.ToLocalTime().ToString("HH:mm:ss");
        StatusText.Text = "已开启 · 正在监听收件箱";
        ConnectionText.Text = $"已连接到 QQ 邮箱 · 上次检查 {checkedAt}";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void EnableButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        if (!App.Instance.EnableEmailOtp(AddressBox.Text, AuthCodeBox.Password, out var error))
        {
            ShowError(error);
            return;
        }

        AuthCodeBox.Clear();
        RefreshStatus();
    }

    private void DisableButton_Click(object sender, RoutedEventArgs e)
    {
        App.Instance.DisableEmailOtp();
        ErrorText.Visibility = Visibility.Collapsed;
        RefreshStatus();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void EmailOtpWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
