using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QingTie.Models;

namespace QingTie.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        var settings = App.Instance.Settings;
        TriggerSpaceRadio.IsChecked = settings.TriggerKey == TriggerKeys.Space;
        TriggerCtrlRadio.IsChecked = settings.TriggerKey == TriggerKeys.RightCtrl;
        TriggerAltRadio.IsChecked = settings.TriggerKey == TriggerKeys.RightAlt;
        KeyboardEnabledCheck.IsChecked = settings.KeyboardEnabled;
        MouseEnabledCheck.IsChecked = settings.MouseEnabled;
        MouseMiddleRadio.IsChecked = settings.MouseTrigger != MouseTriggers.Side;
        MouseSideRadio.IsChecked = settings.MouseTrigger == MouseTriggers.Side;
        PaletteMouseRadio.IsChecked = settings.PopupPosition != PopupPositions.Center;
        PaletteCenterRadio.IsChecked = settings.PopupPosition == PopupPositions.Center;
        IntervalSlider.Value = Math.Clamp(settings.DoubleTapWindowMs, 200, 600);
        IntervalValueText.Text = $"{Math.Round(IntervalSlider.Value):0} 毫秒";
        AutoPasteCheck.IsChecked = settings.AutoPaste;
        StartupCheck.IsChecked = settings.LaunchAtStartup;
        MinimizeCheck.IsChecked = settings.MinimizeToTray;
        DeleteConfirmCheck.IsChecked = settings.ConfirmBeforeDelete;
    }

    private void SettingsWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (TriggerSpaceRadio.IsChecked == true)
        {
            TriggerSpaceRadio.Focus();
        }
        else if (TriggerCtrlRadio.IsChecked == true)
        {
            TriggerCtrlRadio.Focus();
        }
        else
        {
            TriggerAltRadio.Focus();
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

    private void IntervalSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IntervalValueText is not null)
        {
            IntervalValueText.Text = $"{Math.Round(e.NewValue):0} 毫秒";
        }
    }

    private void Settings_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
        }
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            TrySave();
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        TrySave();
    }

    private void TrySave()
    {
        var next = App.Instance.Settings.Clone();
        next.KeyboardEnabled = KeyboardEnabledCheck.IsChecked == true;
        next.MouseEnabled = MouseEnabledCheck.IsChecked == true;
        next.TriggerKey = TriggerSpaceRadio.IsChecked == true
            ? TriggerKeys.Space
            : TriggerCtrlRadio.IsChecked == true
                ? TriggerKeys.RightCtrl
                : TriggerKeys.RightAlt;
        next.MouseTrigger = MouseSideRadio.IsChecked == true
            ? MouseTriggers.Side
            : MouseTriggers.Middle;
        next.PopupPosition = PaletteCenterRadio.IsChecked == true
            ? PopupPositions.Center
            : PopupPositions.MouseBelow;
        next.DoubleTapWindowMs = (int)Math.Round(IntervalSlider.Value / 20) * 20;
        next.AutoPaste = AutoPasteCheck.IsChecked == true;
        next.LaunchAtStartup = StartupCheck.IsChecked == true;
        next.MinimizeToTray = MinimizeCheck.IsChecked == true;
        next.ConfirmBeforeDelete = DeleteConfirmCheck.IsChecked == true;

        if (!App.Instance.TryApplySettings(next, out var error))
        {
            SettingsErrorText.Text = error;
            SettingsErrorText.Visibility = Visibility.Visible;
            return;
        }

        DialogResult = true;
    }
}
