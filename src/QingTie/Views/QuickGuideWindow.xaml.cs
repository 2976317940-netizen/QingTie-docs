using System.Windows;
using System.Windows.Input;
using QingTie.Models;

namespace QingTie.Views;

public partial class QuickGuideWindow : Window
{
    public QuickGuideWindow()
    {
        InitializeComponent();
        BindSettings();
    }

    private void BindSettings()
    {
        var settings = App.Instance.Settings;
        var trigger = TriggerKeys.Get(settings.TriggerKey);
        var keycap = settings.TriggerKey == TriggerKeys.RightCtrl
            ? "Ctrl"
            : settings.TriggerKey == TriggerKeys.RightAlt ? "Alt" : "空格";
        GuideKeycapText1.Text = keycap;
        GuideKeycapText2.Text = keycap;
        GuideMouseText.Text = MouseTriggers.DisplayName(settings.MouseTrigger);

        var keyboardPart = settings.KeyboardEnabled ? trigger.Gesture : string.Empty;
        var mousePart = settings.MouseEnabled ? MouseTriggers.DisplayName(settings.MouseTrigger) : string.Empty;
        GuideStep1Caption.Text = !string.IsNullOrEmpty(keyboardPart) && !string.IsNullOrEmpty(mousePart)
            ? $"{keyboardPart}，或 {mousePart}"
            : !string.IsNullOrEmpty(keyboardPart)
                ? keyboardPart
                : !string.IsNullOrEmpty(mousePart)
                    ? mousePart
                    : "到偏好设置里打开键盘或鼠标触发";

        GuideStep3Caption.Text = settings.AutoPaste
            ? "回到刚才的输入框，内容已经在里面"
            : "内容已复制好，回到输入框按 Ctrl+V 即可";
        GuideResultText.Text = settings.AutoPaste ? "已粘贴" : "已复制";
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

    private void QuickGuideWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void QuickGuideWindow_Closed(object? sender, EventArgs e)
    {
        if (!App.Instance.Settings.GuideSeen)
        {
            App.Instance.Settings.GuideSeen = true;
            App.Instance.SaveData();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void AdjustButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
        App.Instance.MainWindow.OpenSettingsDialog();
    }
}
