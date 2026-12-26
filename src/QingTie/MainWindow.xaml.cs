using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using QingTie.Models;
using QingTie.Services;
using QingTie.Views;

namespace QingTie;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<Snippet> _visibleSnippets = new();
    private CancellationTokenSource? _toastCts;
    private bool _guideOpen;

    public bool AllowClose { get; set; }

    public MainWindow()
    {
        InitializeComponent();
        SnippetItems.ItemsSource = _visibleSnippets;
    }

    private static App AppInstance => App.Instance;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(WndProc);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0 && (uint)msg == App.ShowDashboardMessage)
        {
            handled = true;
            Dispatcher.BeginInvoke(new Action(ShowFromTray));
        }

        return IntPtr.Zero;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        SyncSettingsUi();
        RefreshLibrary();
        if (!AppInstance.Settings.GuideSeen)
        {
            Dispatcher.BeginInvoke(new Action(ShowQuickGuide), DispatcherPriority.ApplicationIdle);
        }
    }

    private void HelpButton_Click(object sender, RoutedEventArgs e)
    {
        ShowQuickGuide();
    }

    private void StepGuide_Click(object sender, MouseButtonEventArgs e)
    {
        ShowQuickGuide();
    }

    private void ShowQuickGuide()
    {
        if (_guideOpen || !IsLoaded)
        {
            return;
        }

        _guideOpen = true;
        try
        {
            var dialog = new QuickGuideWindow { Owner = this };
            dialog.ShowDialog();
        }
        finally
        {
            _guideOpen = false;
        }

        SyncSettingsUi();
    }

    public void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void HideToTray()
    {
        Hide();
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (AllowClose)
        {
            return;
        }

        e.Cancel = true;
        if (AppInstance.Settings.MinimizeToTray)
        {
            HideToTray();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(() => AppInstance.ExitApp()));
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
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
            // The mouse button was released between the event and DragMove.
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        if (AppInstance.Settings.MinimizeToTray)
        {
            HideToTray();
        }
        else
        {
            AppInstance.ExitApp();
        }
    }

    public void SyncSettingsUi()
    {
        if (!IsInitialized)
        {
            return;
        }

        var settings = AppInstance.Settings;
        var trigger = TriggerKeys.Get(settings.TriggerKey);

        KeyboardTriggerToggle.IsChecked = settings.KeyboardEnabled;
        KeyboardTriggerLabel.Text = trigger.Gesture;
        KeyboardTriggerLabel.Opacity = settings.KeyboardEnabled ? 1.0 : 0.45;
        var keycap = settings.TriggerKey == TriggerKeys.RightCtrl
            ? "Ctrl"
            : settings.TriggerKey == TriggerKeys.RightAlt ? "Alt" : "空格";
        KeyboardKeycapText.Text = keycap;
        KeyboardKeycapText2.Text = keycap;
        RibbonKeycapText1.Text = keycap;
        RibbonKeycapText2.Text = keycap;
        KeyboardKeycapText.Opacity = settings.KeyboardEnabled ? 1.0 : 0.45;
        KeyboardKeycapText2.Opacity = settings.KeyboardEnabled ? 1.0 : 0.45;
        RibbonKeycapText1.Opacity = settings.KeyboardEnabled ? 1.0 : 0.45;
        RibbonKeycapText2.Opacity = settings.KeyboardEnabled ? 1.0 : 0.45;

        MouseTriggerToggle.IsChecked = settings.MouseEnabled;
        MouseTriggerLabel.Text = MouseTriggers.DisplayName(settings.MouseTrigger);
        MouseTriggerLabel.Opacity = settings.MouseEnabled ? 1.0 : 0.45;

        HeroTitleText.Text = settings.KeyboardEnabled
            ? (settings.TriggerKey == TriggerKeys.Space
                ? "两下空格，\n即刻粘贴。"
                : "轻按两下，\n即刻粘贴。")
            : settings.MouseEnabled
                ? "轻点两下，\n即刻粘贴。"
                : "轻按两下，\n即刻粘贴。";

        AutoPasteToggle.IsChecked = settings.AutoPaste;
        StartupToggle.IsChecked = settings.LaunchAtStartup;
        PhoneRelayBadgeText.Text = AppInstance.PhoneRelay?.IsRunning == true ? "已开启" : "未开启";
        EmailOtpBadgeText.Text = AppInstance.EmailOtp?.IsRunning == true ? "已开启" : "未开启";
    }

    public void RefreshLibrary()
    {
        if (!IsLoaded)
        {
            return;
        }

        var query = SearchBox.Text.Trim();
        var filtered = string.IsNullOrEmpty(query)
            ? AppInstance.Snippets.ToList()
            : AppInstance.Snippets.Where(snippet =>
                snippet.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                snippet.Content.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        _visibleSnippets.Clear();
        foreach (var snippet in filtered)
        {
            _visibleSnippets.Add(snippet);
        }

        var hasAny = AppInstance.Snippets.Count > 0;
        var hasVisible = filtered.Count > 0;
        LibraryScroll.Visibility = hasVisible ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = hasAny ? Visibility.Collapsed : Visibility.Visible;
        NoResultsState.Visibility = hasAny && !hasVisible ? Visibility.Visible : Visibility.Collapsed;
        SummaryText.Text = $"共 {AppInstance.Snippets.Count} 条 · 仅保存在本机";
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchPlaceholder is null)
        {
            return;
        }

        var hasText = !string.IsNullOrEmpty(SearchBox.Text);
        SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearSearchButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        RefreshLibrary();
    }

    private void SearchBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        SearchContainer.BorderBrush = (Brush)FindResource("AccentBrush");
    }

    private void SearchBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        SearchContainer.BorderBrush = (Brush)FindResource("LineBrush");
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void ClearSearchFromNoResults_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        OpenEditor(existing: null, presetTitle: null);
    }

    private void TemplateButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string title })
        {
            OpenEditor(existing: null, presetTitle: title);
        }
    }

    private void EditSnippet_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Snippet snippet })
        {
            OpenEditor(snippet, presetTitle: null);
        }
    }

    private void DeleteSnippet_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Snippet snippet })
        {
            return;
        }

        var dontAskAgain = false;
        if (AppInstance.Settings.ConfirmBeforeDelete)
        {
            var dialog = new ConfirmWindow(
                "删除这条内容？",
                $"“{snippet.Title}”将从快捷内容中移除，之后双击空格时不会再出现。",
                confirmText: "删除",
                cancelText: "取消",
                isDanger: true,
                showDontAskAgain: true)
            {
                Owner = this
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            dontAskAgain = dialog.DontAskAgain;
        }

        if (dontAskAgain)
        {
            AppInstance.Settings.ConfirmBeforeDelete = false;
        }

        AppInstance.Snippets.Remove(snippet);
        AppInstance.SaveData();
        RefreshLibrary();
        ShowToast($"已删除「{snippet.Title}」");
    }

    private void CopySnippet_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Snippet snippet })
        {
            return;
        }

        if (PasteService.TryCopyToClipboard(snippet.Content, out var error))
        {
            AppInstance.MarkSnippetUsed(snippet);
            ShowToast($"已复制「{snippet.Title}」到剪贴板");
        }
        else
        {
            ShowToast(error ?? "复制失败，请稍后再试。", isError: true);
        }
    }

    private void OpenEditor(Snippet? existing, string? presetTitle)
    {
        var dialog = new SnippetEditorWindow(
            existing,
            presetTitle,
            AppInstance.GetSuggestedAccent(existing))
        {
            Owner = this
        };

        if (dialog.ShowDialog() != true || dialog.Result is not Snippet result)
        {
            return;
        }

        if (existing is null)
        {
            AppInstance.Snippets.Insert(0, result);
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Clear();
            }
        }
        else
        {
            var index = AppInstance.Snippets.FindIndex(snippet => snippet.Id == existing.Id);
            if (index >= 0)
            {
                AppInstance.Snippets[index] = result;
            }
            else
            {
                AppInstance.Snippets.Insert(0, result);
            }
        }

        AppInstance.SaveData();
        RefreshLibrary();
        ShowToast(existing is null ? "已添加到快捷内容" : "修改已保存");
    }

    private void KeyboardTriggerToggle_Click(object sender, RoutedEventArgs e)
    {
        var enabled = KeyboardTriggerToggle.IsChecked == true;
        AppInstance.SetKeyboardEnabled(enabled);
        ShowToast(enabled ? "键盘触发已开启" : "键盘触发已关闭");
    }

    private void MouseTriggerToggle_Click(object sender, RoutedEventArgs e)
    {
        var enabled = MouseTriggerToggle.IsChecked == true;
        AppInstance.SetMouseEnabled(enabled);
        ShowToast(enabled ? "鼠标触发已开启" : "鼠标触发已关闭");
    }

    private void AutoPasteToggle_Click(object sender, RoutedEventArgs e)
    {
        var autoPaste = AutoPasteToggle.IsChecked == true;
        AppInstance.SetAutoPaste(autoPaste);
        ShowToast(autoPaste ? "已开启：选完内容后自动粘贴" : "已关闭自动粘贴：选完内容后只复制到剪贴板");
    }

    private void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        var wanted = StartupToggle.IsChecked == true;
        var next = AppInstance.Settings.Clone();
        next.LaunchAtStartup = wanted;
        if (!AppInstance.TryApplySettings(next, out var error))
        {
            ShowToast(error, isError: true);
            SyncSettingsUi();
            return;
        }

        ShowToast(wanted ? "已开启开机自动启动" : "已关闭开机自动启动");
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        OpenSettingsDialog();
    }

    private void PhoneRelayButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PhoneRelayWindow { Owner = this };
        dialog.ShowDialog();
        SyncSettingsUi();
    }

    private void EmailOtpButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new EmailOtpWindow { Owner = this };
        dialog.ShowDialog();
        SyncSettingsUi();
    }

    private void HistoryButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OtpHistoryWindow { Owner = this };
        dialog.ShowDialog();
    }

    public void OpenSettingsDialog()
    {
        var dialog = new SettingsWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            SyncSettingsUi();
            RefreshLibrary();
            ShowToast("偏好设置已保存");
        }
    }

    public async void ShowToast(string message, bool isError = false)
    {
        _toastCts?.Cancel();
        var cts = new CancellationTokenSource();
        _toastCts = cts;

        ToastText.Text = message;
        ToastBorder.Background = (Brush)FindResource(isError ? "ErrorBrush" : "InkBrush");
        ToastBorder.BeginAnimation(OpacityProperty, null);
        ToastBorder.Opacity = 0;
        ToastBorder.Visibility = Visibility.Visible;
        ToastBorder.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));

        try
        {
            await Task.Delay(isError ? 4200 : 2100, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested)
        {
            return;
        }

        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180));
        fadeOut.Completed += (_, _) =>
        {
            if (_toastCts != cts)
            {
                return;
            }

            ToastBorder.BeginAnimation(OpacityProperty, null);
            ToastBorder.Opacity = 0;
            ToastBorder.Visibility = Visibility.Collapsed;
        };
        ToastBorder.BeginAnimation(OpacityProperty, fadeOut);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.N)
        {
            e.Handled = true;
            OpenEditor(existing: null, presetTitle: null);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.OemComma)
        {
            e.Handled = true;
            OpenSettingsDialog();
        }
    }
}
