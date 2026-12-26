using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using QingTie.Services;

namespace QingTie.Views;

public partial class OtpHistoryWindow : Window
{
    public OtpHistoryWindow()
    {
        InitializeComponent();
    }

    private void OtpHistoryWindow_Loaded(object sender, RoutedEventArgs e)
    {
        SubtitleText.Text = $"全部记录只保存在本机 · {App.Instance.Store.DirectoryPath}";
        RefreshHistory();
        RefreshLog();
        App.Instance.OtpHistory.Changed += OnHistoryChanged;
    }

    private void OtpHistoryWindow_Closed(object? sender, EventArgs e)
    {
        App.Instance.OtpHistory.Changed -= OnHistoryChanged;
    }

    private void OnHistoryChanged()
    {
        Dispatcher.BeginInvoke(new Action(RefreshHistory));
    }

    private void RefreshHistory()
    {
        var entries = App.Instance.OtpHistory.Entries;
        HistoryList.ItemsSource = entries;
        HistoryCountText.Text = $"共 {entries.Count} 条 · 最近 {OtpHistoryStore.MaxEntries} 条";
        HistoryEmpty.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshLog()
    {
        var text = AppLog.ReadText();
        LogText.Text = string.IsNullOrWhiteSpace(text) ? "暂无运行日志。" : text;
        LogText.ScrollToEnd();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshHistory();
        RefreshLog();
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            this,
            "会清空全部验证码记录和运行日志，且无法恢复。\n\n只影响本机记录，不会影响快捷内容、设置或邮箱授权码。",
            "清空记录与日志？",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        App.Instance.OtpHistory.Clear();
        AppLog.Clear();
        AppLog.Info("已清空验证码记录与运行日志");
        RefreshHistory();
        RefreshLog();
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{App.Instance.Store.DirectoryPath}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "无法打开数据文件夹：" + ex.Message, "轻贴",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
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

    private void OtpHistoryWindow_PreviewKeyDown(object sender, KeyEventArgs e)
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
