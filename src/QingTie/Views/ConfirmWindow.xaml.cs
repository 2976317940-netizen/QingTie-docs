using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace QingTie.Views;

public partial class ConfirmWindow : Window
{
    private readonly bool _showCancel;

    public ConfirmWindow(
        string title,
        string message,
        string confirmText = "确定",
        string cancelText = "取消",
        bool isDanger = false,
        bool showCancel = true,
        bool showDontAskAgain = false)
    {
        InitializeComponent();
        _showCancel = showCancel;
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        CancelButton.Content = cancelText;
        CancelButton.Visibility = showCancel ? Visibility.Visible : Visibility.Collapsed;
        DontAskAgainCheck.Visibility = showDontAskAgain ? Visibility.Visible : Visibility.Collapsed;

        if (isDanger)
        {
            ConfirmButton.Style = (Style)FindResource("DangerButton");
            IconCircle.Background = (Brush)FindResource("ErrorSoftBrush");
            IconGlyph.Foreground = (Brush)FindResource("ErrorBrush");
            IconGlyph.Text = "\uE7BA";
        }
        else
        {
            ConfirmButton.Style = (Style)FindResource("PrimaryButton");
            IconCircle.Background = (Brush)FindResource("AccentSoftBrush");
            IconGlyph.Foreground = (Brush)FindResource("AccentBrush");
            IconGlyph.Text = "\uE946";
        }
    }

    public bool DontAskAgain => DontAskAgainCheck.IsChecked == true;

    private void ConfirmWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_showCancel)
        {
            CancelButton.Focus();
        }
        else
        {
            ConfirmButton.Focus();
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

    private void ConfirmWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
        }
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
