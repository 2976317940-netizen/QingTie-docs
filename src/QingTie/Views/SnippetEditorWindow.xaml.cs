using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QingTie.Models;

namespace QingTie.Views;

public partial class SnippetEditorWindow : Window
{
    private readonly Snippet? _existing;
    private readonly List<(string Hex, Border Ring)> _swatchRings = new();
    private string _selectedAccent;

    public SnippetEditorWindow(Snippet? existing, string? presetTitle, string suggestedAccent)
    {
        InitializeComponent();
        _existing = existing;
        _selectedAccent = App.AccentPalette.Contains(suggestedAccent)
            ? suggestedAccent
            : App.AccentPalette[0];

        if (existing is not null)
        {
            Title = "编辑快捷内容";
            TitleText.Text = "编辑快捷内容";
            SubtitleText.Text = "保存后，双击空格时立即使用修改后的内容。";
            TitleBox.Text = existing.Title;
            ContentBox.Text = existing.Content;
            SaveButton.Content = "保存修改";
        }
        else if (!string.IsNullOrWhiteSpace(presetTitle))
        {
            TitleBox.Text = presetTitle;
        }

        BuildSwatches();
        UpdateTextHints();
    }

    public Snippet? Result { get; private set; }

    private void BuildSwatches()
    {
        SwatchesPanel.Children.Clear();
        _swatchRings.Clear();

        foreach (var hex in App.AccentPalette)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var dot = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(color),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var ring = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.Transparent,
                Child = dot
            };
            var button = new Button
            {
                Style = (Style)FindResource("SwatchButtonStyle"),
                Content = ring,
                Tag = hex,
                Margin = new Thickness(0, 0, 3, 0),
                ToolTip = "选择这个颜色"
            };
            button.Click += Swatch_Click;
            SwatchesPanel.Children.Add(button);
            _swatchRings.Add((hex, ring));
        }

        UpdateSwatchSelection();
    }

    private void UpdateSwatchSelection()
    {
        var ink = (Brush)FindResource("InkBrush");
        foreach (var (hex, ring) in _swatchRings)
        {
            ring.BorderBrush = string.Equals(hex, _selectedAccent, StringComparison.OrdinalIgnoreCase)
                ? ink
                : Brushes.Transparent;
        }
    }

    private void Swatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string hex })
        {
            _selectedAccent = hex;
            UpdateSwatchSelection();
        }
    }

    private void Editor_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateTextHints();
        if (string.IsNullOrEmpty(TitleBox.Text))
        {
            TitleBox.Focus();
        }
        else
        {
            ContentBox.Focus();
            ContentBox.CaretIndex = ContentBox.Text.Length;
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

    private void TitleBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            ContentBox.Focus();
        }
    }

    private void TitleBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateTextHints();
        HideError();
    }

    private void ContentBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateTextHints();
        HideError();
    }

    private void UpdateTextHints()
    {
        if (TitlePlaceholder is null || ContentPlaceholder is null || CountText is null)
        {
            return;
        }

        TitlePlaceholder.Visibility = string.IsNullOrEmpty(TitleBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        ContentPlaceholder.Visibility = string.IsNullOrEmpty(ContentBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        CountText.Text = $"{ContentBox.Text.Length} / 2000";
    }

    private void Editor_PreviewKeyDown(object sender, KeyEventArgs e)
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
        var title = TitleBox.Text.Trim();
        var content = ContentBox.Text;

        if (string.IsNullOrWhiteSpace(title))
        {
            ShowError("请填写名称，例如「QQ 号」或「手机号」。");
            TitleBox.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            ShowError("请填写要粘贴的内容。");
            ContentBox.Focus();
            return;
        }

        content = content.Replace("\0", string.Empty);
        var snippet = _existing?.Clone() ?? new Snippet
        {
            Id = Guid.NewGuid().ToString("N"),
            CreatedAtUtc = DateTime.UtcNow
        };
        snippet.Title = title;
        snippet.Content = content;
        snippet.AccentHex = _selectedAccent;
        snippet.UpdatedAtUtc = DateTime.UtcNow;

        Result = snippet;
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void HideError()
    {
        if (ErrorText is not null && ErrorText.Visibility == Visibility.Visible)
        {
            ErrorText.Visibility = Visibility.Collapsed;
        }
    }
}
