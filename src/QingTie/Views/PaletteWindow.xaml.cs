using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using QingTie.Models;
using QingTie.Services;

namespace QingTie.Views;

public partial class PaletteWindow : Window
{
    private readonly ObservableCollection<PaletteItem> _items = new();
    private IntPtr _targetHwnd;
    private bool _isOpen;
    private bool _opening;
    private bool _allowClose;
    private readonly NativeMethods.LowLevelMouseProc _outsideClickCallback;
    private IntPtr _outsideClickHook;

    public PaletteWindow()
    {
        InitializeComponent();
        SnippetList.ItemsSource = _items;
        _outsideClickCallback = PaletteMouseHookCallback;
    }

    public bool IsOpen => _isOpen;
    public event Action<Snippet, IntPtr>? SnippetActivated;
    public event Action? OpenDashboardRequested;

    internal void Open(
        IntPtr targetWindow,
        IReadOnlyList<Snippet> snippets,
        bool autoPaste,
        string? popupPosition = PopupPositions.MouseBelow)
    {
        if (_isOpen)
        {
            return;
        }

        _isOpen = true;
        _opening = true;
        _targetHwnd = targetWindow;

        _items.Clear();
        for (var i = 0; i < snippets.Count; i++)
        {
            _items.Add(new PaletteItem(snippets[i], i + 1));
        }

        var hasItems = _items.Count > 0;
        SnippetList.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        EmptyPanel.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        FooterHintText.Text = hasItems
            ? "点击选择 · 1–9 快选 · 点击外部关闭"
            : "Esc 取消 · 点击外部关闭";
        FooterKeycapPanel.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        FooterActionText.Text = hasItems
            ? (autoPaste ? "Enter 粘贴" : "Enter 复制")
            : "Enter 打开轻贴";

        SnippetList.SelectedIndex = hasItems ? 0 : -1;
        Opacity = 0;
        Show();
        UpdateLayout();
        PositionForTarget(targetWindow, popupPosition);

        Topmost = true;
        Activate();
        if (hasItems)
        {
            SnippetList.Focus();
            Keyboard.Focus(SnippetList);
            if (SnippetList.SelectedIndex < 0)
            {
                SnippetList.SelectedIndex = 0;
            }
        }
        else
        {
            EmptyOpenButton.Focus();
        }

        if (!IsActive)
        {
            var ownHandle = new WindowInteropHelper(this).Handle;
            NativeMethods.SetForegroundWindow(ownHandle);
            Activate();
        }

        Opacity = 1;
        _opening = false;
        if (_isOpen)
        {
            InstallOutsideClickWatcher();
        }
    }

    private void PositionForTarget(IntPtr targetWindow, string? popupPosition)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out var windowRect))
        {
            return;
        }

        var windowWidth = windowRect.Right - windowRect.Left;
        var windowHeight = windowRect.Bottom - windowRect.Top;
        NativeMethods.GetCursorPos(out var cursor);
        var work = popupPosition == PopupPositions.Center
            ? NativeMethods.GetWorkAreaForWindow(targetWindow)
            : NativeMethods.GetWorkArea(cursor.X, cursor.Y);
        var (x, y) = PalettePlacement.Calculate(
            popupPosition,
            windowWidth,
            windowHeight,
            work,
            cursor.X,
            cursor.Y);

        NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HWND_TOPMOST,
            x,
            y,
            0,
            0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    private void Palette_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            ClosePalette(restoreFocus: true);
            return;
        }

        if (_items.Count == 0)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                OpenDashboardFromPalette();
            }

            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                e.Handled = true;
                MoveSelection(1);
                return;
            case Key.Up:
                e.Handled = true;
                MoveSelection(-1);
                return;
            case Key.Home:
                e.Handled = true;
                SetSelectedIndex(0);
                return;
            case Key.End:
                e.Handled = true;
                SetSelectedIndex(_items.Count - 1);
                return;
            case Key.Enter:
                e.Handled = true;
                ActivateSelected();
                return;
        }

        if (Keyboard.Modifiers == ModifierKeys.None && TryGetNumber(e.Key, out var number) &&
            number >= 1 && number <= _items.Count)
        {
            e.Handled = true;
            SetSelectedIndex(number - 1);
            ActivateSelected();
        }
    }

    private static bool TryGetNumber(Key key, out int number)
    {
        var value = (int)key;
        var d1 = (int)Key.D1;
        var d9 = (int)Key.D9;
        if (value >= d1 && value <= d9)
        {
            number = value - d1 + 1;
            return true;
        }

        var numPad1 = (int)Key.NumPad1;
        var numPad9 = (int)Key.NumPad9;
        if (value >= numPad1 && value <= numPad9)
        {
            number = value - numPad1 + 1;
            return true;
        }

        number = 0;
        return false;
    }

    private void MoveSelection(int delta)
    {
        if (_items.Count == 0)
        {
            return;
        }

        var current = SnippetList.SelectedIndex;
        var next = current < 0 ? 0 : (current + delta + _items.Count) % _items.Count;
        SetSelectedIndex(next);
    }

    private void SetSelectedIndex(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            return;
        }

        SnippetList.SelectedIndex = index;
        SnippetList.ScrollIntoView(_items[index]);
    }

    private void SnippetList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SnippetList.SelectedItem is not null && _isOpen)
        {
            SnippetList.ScrollIntoView(SnippetList.SelectedItem);
        }
    }

    private void PaletteItem_MouseEnter(object sender, MouseEventArgs e)
    {
        if (!_isOpen || sender is not ListBoxItem item)
        {
            return;
        }

        var index = SnippetList.ItemContainerGenerator.IndexFromContainer(item);
        if (index >= 0 && index != SnippetList.SelectedIndex)
        {
            SetSelectedIndex(index);
        }
    }

    private void PaletteItem_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isOpen || sender is not ListBoxItem { DataContext: PaletteItem item })
        {
            return;
        }

        e.Handled = true;
        ActivateItem(item);
    }

    private void ActivateSelected()
    {
        if (SnippetList.SelectedItem is PaletteItem item)
        {
            ActivateItem(item);
        }
    }

    private void ActivateItem(PaletteItem item)
    {
        if (!_isOpen)
        {
            return;
        }

        var target = _targetHwnd;
        _isOpen = false;
        _opening = false;
        _targetHwnd = IntPtr.Zero;
        StopOutsideClickWatcher();
        Hide();
        SnippetActivated?.Invoke(item.Snippet, target);
    }

    private void ClosePalette(bool restoreFocus)
    {
        if (!_isOpen)
        {
            return;
        }

        var target = _targetHwnd;
        _isOpen = false;
        _opening = false;
        _targetHwnd = IntPtr.Zero;
        StopOutsideClickWatcher();
        Hide();

        if (restoreFocus && target != IntPtr.Zero)
        {
            RestoreFocusSoon(target);
        }
    }

    private async void RestoreFocusSoon(IntPtr target)
    {
        await Task.Delay(35);
        if (!_isOpen)
        {
            NativeMethods.RestoreForegroundWindow(target);
        }
    }

    private void EmptyOpenButton_Click(object sender, RoutedEventArgs e)
    {
        OpenDashboardFromPalette();
    }

    private void OpenDashboardFromPalette()
    {
        _isOpen = false;
        _opening = false;
        _targetHwnd = IntPtr.Zero;
        StopOutsideClickWatcher();
        Hide();
        OpenDashboardRequested?.Invoke();
    }

    private void InstallOutsideClickWatcher()
    {
        if (_outsideClickHook != IntPtr.Zero)
        {
            return;
        }

        _outsideClickHook = NativeMethods.SetWindowsHookExMouse(
            NativeMethods.WH_MOUSE_LL,
            _outsideClickCallback,
            NativeMethods.GetModuleHandle(null),
            0);
    }

    private void StopOutsideClickWatcher()
    {
        var hook = _outsideClickHook;
        _outsideClickHook = IntPtr.Zero;
        if (hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(hook);
        }
    }

    private IntPtr PaletteMouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && _isOpen && !_opening)
            {
                var message = wParam.ToInt32();
                if (message is NativeMethods.WM_LBUTTONDOWN
                    or NativeMethods.WM_RBUTTONDOWN
                    or NativeMethods.WM_MBUTTONDOWN
                    or NativeMethods.WM_XBUTTONDOWN
                    or NativeMethods.WM_NCLBUTTONDOWN
                    or NativeMethods.WM_NCRBUTTONDOWN
                    or NativeMethods.WM_NCMBUTTONDOWN
                    or NativeMethods.WM_NCXBUTTONDOWN)
                {
                    var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                    var point = data.pt;
                    Dispatcher.BeginInvoke(
                        new Action(() => DismissIfOutside(point)),
                        DispatcherPriority.Input);
                }
            }
        }
        catch
        {
            // Never let a dismissal check interfere with system mouse input.
        }

        return NativeMethods.CallNextHookEx(_outsideClickHook, nCode, wParam, lParam);
    }

    private void DismissIfOutside(NativeMethods.POINT screenPoint)
    {
        if (!_isOpen || _opening || !IsVisible)
        {
            return;
        }

        if (!IsPointInsideCard(screenPoint))
        {
            ClosePalette(restoreFocus: false);
        }
    }

    private bool IsPointInsideCard(NativeMethods.POINT screenPoint)
    {
        try
        {
            var local = CardRoot.PointFromScreen(new Point(screenPoint.X, screenPoint.Y));
            if (local.X < 0 || local.Y < 0 ||
                local.X >= CardRoot.ActualWidth || local.Y >= CardRoot.ActualHeight)
            {
                return false;
            }

            return CardRoot.InputHitTest(local) is not null;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void Palette_Deactivated(object? sender, EventArgs e)
    {
        if (_opening || !_isOpen)
        {
            return;
        }

        ClosePalette(restoreFocus: false);
    }

    private void Palette_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        ClosePalette(restoreFocus: true);
    }

    public void ForceClose()
    {
        _allowClose = true;
        _isOpen = false;
        _opening = false;
        _targetHwnd = IntPtr.Zero;
        StopOutsideClickWatcher();
        if (IsVisible)
        {
            Close();
        }
    }
}
