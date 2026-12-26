using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;
using QingTie.Services;

namespace QingTie.Views;

public partial class PhoneRelayWindow : Window
{
    public PhoneRelayWindow()
    {
        InitializeComponent();
        Activated += (_, _) => RefreshUi();
    }

    private void PhoneRelayWindow_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshUi();
    }

    private void RefreshUi()
    {
        var app = App.Instance;
        var running = app.PhoneRelay.IsRunning;
        var accent = (Brush)FindResource("AccentBrush");
        var accentSoft = (Brush)FindResource("AccentSoftBrush");
        var idleTrack = (Brush)FindResource("LineBrush");
        var muted = (Brush)FindResource("MutedBrush");
        StatusDot.Fill = running ? accent : muted;
        StatusPill.Background = running ? accentSoft : idleTrack;
        StatusText.Text = running ? "已开启 · 等待手机发送验证码" : "尚未开启";
        QrPanel.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        DisabledPanel.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        DisableButton.Visibility = running ? Visibility.Visible : Visibility.Collapsed;

        if (!running)
        {
            return;
        }

        var hosts = PhoneRelayNetwork.GetLocalIPv4Addresses();
        if (hosts.Count == 0)
        {
            QrImage.Source = null;
            QrCaption.Text = "未检测到局域网";
            AddressText.Text = "请把电脑连接到 Wi-Fi 或网线";
            RegenerateButton.IsEnabled = false;
            ShowError("未检测到可用的局域网地址。连接网络后重新打开此页面即可生成二维码。");
            return;
        }

        var payload = PhoneRelayProtocol.BuildPairingJson(
            hosts,
            app.Settings.PhoneRelayPort,
            app.Settings.PhoneRelayKey);
        QrImage.Source = BuildQrBitmap(payload);
        QrCaption.Text = "手机扫码配对";
        AddressText.Text = $"电脑地址  {hosts[0]}:{app.Settings.PhoneRelayPort}";
        RegenerateButton.IsEnabled = true;
        RelayErrorText.Visibility = Visibility.Collapsed;
    }

    private static BitmapSource BuildQrBitmap(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(8);
        using var stream = new MemoryStream(png);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private void EnableButton_Click(object sender, RoutedEventArgs e)
    {
        if (!App.Instance.EnablePhoneRelay(out var error))
        {
            ShowError(error);
            return;
        }

        RelayErrorText.Visibility = Visibility.Collapsed;
        RefreshUi();
    }

    private void DisableButton_Click(object sender, RoutedEventArgs e)
    {
        App.Instance.DisablePhoneRelay();
        RelayErrorText.Visibility = Visibility.Collapsed;
        RefreshUi();
    }

    private void RegenerateButton_Click(object sender, RoutedEventArgs e)
    {
        var confirm = new ConfirmWindow(
            "更换配对二维码？",
            "旧的手机会立即失效，需要用新二维码重新扫码配对。",
            confirmText: "更换",
            cancelText: "取消")
        {
            Owner = this
        };
        if (confirm.ShowDialog() != true)
        {
            return;
        }

        if (!App.Instance.RegeneratePhoneRelayKey(out var error))
        {
            ShowError(error);
        }

        RefreshUi();
    }

    private void ShowError(string message)
    {
        RelayErrorText.Text = message;
        RelayErrorText.Visibility = Visibility.Visible;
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

    private void PhoneRelayWindow_PreviewKeyDown(object sender, KeyEventArgs e)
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
