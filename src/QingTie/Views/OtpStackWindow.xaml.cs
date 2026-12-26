using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using QingTie.Services;

namespace QingTie.Views;

/// <summary>
/// One top-level window owns every OTP card. Expand/collapse only changes
/// layout inside this window (no moving/hiding/showing top-level windows and
/// no z-order changes), which removes the multi-window compositor flicker.
/// A fixed, bottom-anchored window height allows the layout to grow upward
/// without resizing; transparent empty space passes mouse input through.
/// </summary>
public partial class OtpStackWindow : Window
{
    private const int MaxCards = 3;
    private const int WindowPaddingDip = 24;
    private const int CollapsedGapBeforeNewest = 0;
    private const int ExpandedGapDip = 12;
    private const int WmNcHitTest = 0x0084;
    private const int HtTransparent = -1;

    private readonly List<OtpCardControl> _cards = new();
    private readonly DispatcherTimer _hoverTimer;
    private HwndSource? _source;
    private bool _isExpanded;
    private bool _closing;
    private int _outsideTicks;

    public OtpStackWindow()
    {
        InitializeComponent();
        _hoverTimer = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = TimeSpan.FromMilliseconds(80)
        };
        _hoverTimer.Tick += (_, _) => PollHover();
    }

    internal IReadOnlyList<OtpCardControl> Cards => _cards;
    internal bool IsExpanded => _isExpanded;

    public void AddOtp(PhoneOtp otp, IntPtr targetWindow, string channelLabel, string sourcePrefix)
    {
        while (_cards.Count >= MaxCards)
        {
            var oldest = _cards[0];
            _cards.RemoveAt(0);
            DetachCard(oldest);
        }

        var card = new OtpCardControl(otp, targetWindow, channelLabel, sourcePrefix);
        card.Dismissed += OnCardDismissed;
        card.Expired += OnCardExpired;
        _cards.Add(card);
        ContentHost.Children.Add(card);
        if (_cards.Count == 1)
        {
            _isExpanded = false;
        }

        RefreshLayout();
    }

    public void StartHoverPolling()
    {
        if (!_hoverTimer.IsEnabled)
        {
            _hoverTimer.Start();
        }
    }

    public void PositionToCorner(IntPtr targetWindow)
    {
        UpdateLayout();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            Opacity = 1;
            return;
        }

        NativeMethods.GetCursorPos(out var cursor);
        var work = targetWindow != IntPtr.Zero && NativeMethods.IsWindow(targetWindow)
            ? NativeMethods.GetWorkAreaForWindow(targetWindow)
            : NativeMethods.GetWorkArea(cursor.X, cursor.Y);
        var dpi = VisualTreeHelper.GetDpi(this);
        var marginX = (int)Math.Round(18 * dpi.DpiScaleX);
        var marginY = (int)Math.Round(18 * dpi.DpiScaleY);
        var x = work.Right - (rect.Right - rect.Left) - marginX;
        var y = work.Bottom - (rect.Bottom - rect.Top) - marginY;
        if (rect.Left != x || rect.Top != y)
        {
            NativeMethods.SetWindowPos(
                hwnd,
                NativeMethods.HWND_TOPMOST,
                x,
                y,
                0,
                0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        Opacity = 1;
    }

    private void RefreshLayout()
    {
        var count = _cards.Count;
        if (count == 0)
        {
            return;
        }

        var expanded = _isExpanded && count > 1;
        CapBorder.Visibility = !expanded && count > 1 ? Visibility.Visible : Visibility.Collapsed;
        for (var i = 0; i < count; i++)
        {
            var card = _cards[i];
            var visible = expanded || i == count - 1;
            card.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            card.Margin = new Thickness(
                0,
                0,
                0,
                expanded && i < count - 1 ? ExpandedGapDip : CollapsedGapBeforeNewest);
            card.SetJoinedTop(!expanded && count > 1 && i == count - 1);
        }

        if (!expanded && count > 1)
        {
            CapTitleText.Text = $"还有 {count - 1} 个旧验证码";
            CapSourcesText.Text = SummarizeOldSources(count - 1);
            CapHintText.Text = $"鼠标停留此处 · 展开全部 {count} 个";
        }

        UpdateLayout();
        foreach (var card in _cards)
        {
            card.RefreshCountdown();
        }
    }

    private string SummarizeOldSources(int oldCount)
    {
        var groups = _cards
            .Take(oldCount)
            .Select(card => string.IsNullOrWhiteSpace(card.SourceName) ? "未知来源" : card.SourceName.Trim())
            .GroupBy(name => name, StringComparer.Ordinal)
            .Select(group => group.Count() > 1 ? $"{group.Key} ×{group.Count()}" : group.Key);
        return string.Join(" · ", groups);
    }

    private void OnCardDismissed(OtpCardControl card, OtpDismissKind kind)
    {
        if (kind is OtpDismissKind.Copied or OtpDismissKind.Pasted)
        {
            CloseOlderCardsFromSameSource(card);
        }

        RemoveCard(card, restoreTarget: kind != OtpDismissKind.Pasted);
    }

    /// <summary>
    /// After copying the newest code from a software/service, earlier still-open
    /// cards from that same sender are obsolete: close them. Never close newer
    /// cards or cards from other senders.
    /// </summary>
    private void CloseOlderCardsFromSameSource(OtpCardControl copiedCard)
    {
        var sender = copiedCard.SourceName?.Trim();
        if (string.IsNullOrEmpty(sender) || sender == "未知来源" || sender == "手机短信")
        {
            return;
        }

        var index = _cards.IndexOf(copiedCard);
        if (index <= 0)
        {
            return;
        }

        var olderSameSource = _cards
            .Take(index)
            .Where(card => string.Equals(card.SourceName?.Trim(), sender, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var older in olderSameSource)
        {
            RemoveCard(older, restoreTarget: false);
        }
    }

    private void OnCardExpired(OtpCardControl card)
    {
        RemoveCard(card, restoreTarget: false);
    }

    private void RemoveCard(OtpCardControl card, bool restoreTarget)
    {
        if (!_cards.Remove(card))
        {
            return;
        }

        DetachCard(card);
        if (restoreTarget && card.TargetWindow != IntPtr.Zero && NativeMethods.IsWindow(card.TargetWindow))
        {
            RestoreTargetSoon(card.TargetWindow);
        }

        if (_cards.Count == 0)
        {
            CloseStack();
            return;
        }

        if (_cards.Count == 1)
        {
            _isExpanded = false;
        }

        RefreshLayout();
    }

    private void DetachCard(OtpCardControl card)
    {
        card.Dismissed -= OnCardDismissed;
        card.Expired -= OnCardExpired;
        card.StopTimer();
        ContentHost.Children.Remove(card);
    }

    private async void RestoreTargetSoon(IntPtr target)
    {
        await Task.Delay(35);
        if (NativeMethods.IsWindow(target))
        {
            NativeMethods.RestoreForegroundWindow(target);
        }
    }

    private void CloseStack()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _hoverTimer.Stop();
        Close();
    }

    private void PollHover()
    {
        if (_closing || _cards.Count == 0)
        {
            return;
        }

        NativeMethods.GetCursorPos(out var cursor);
        UpdateHoverAt(cursor.X, cursor.Y);
    }

    internal void UpdateHoverAt(int x, int y)
    {
        if (_closing || _cards.Count == 0)
        {
            return;
        }

        if (_isExpanded)
        {
            if (IsPointInContent(x, y))
            {
                _outsideTicks = 0;
            }
            else if (++_outsideTicks >= 3)
            {
                _isExpanded = false;
                _outsideTicks = 0;
                RefreshLayout();
            }

            return;
        }

        if (_cards.Count < 2 || CapBorder.Visibility != Visibility.Visible)
        {
            return;
        }

        if (!IsPointInCapStrip(x, y))
        {
            return;
        }

        _isExpanded = true;
        _outsideTicks = 0;
        RefreshLayout();
    }

    internal bool TryGetContentRect(out NativeMethods.RECT rect)
    {
        rect = default;
        UpdateLayout();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out var windowRect))
        {
            return false;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var padX = (int)Math.Round(WindowPaddingDip * dpi.DpiScaleX);
        var padY = (int)Math.Round(WindowPaddingDip * dpi.DpiScaleY);
        var contentHeight = (int)Math.Round(ContentHost.ActualHeight * dpi.DpiScaleY);
        var bottom = windowRect.Bottom - padY;
        rect = new NativeMethods.RECT
        {
            Left = windowRect.Left + padX,
            Right = windowRect.Right - padX,
            Bottom = bottom,
            Top = bottom - contentHeight
        };
        return rect.Right > rect.Left && rect.Bottom > rect.Top;
    }

    private bool IsPointInContent(int x, int y)
    {
        return TryGetContentRect(out var rect) &&
               x >= rect.Left && x <= rect.Right && y >= rect.Top && y <= rect.Bottom;
    }

    private bool IsPointInCapStrip(int x, int y)
    {
        if (!TryGetContentRect(out var rect) || !CapBorder.IsVisible)
        {
            return false;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var capHeight = (int)Math.Round(CapBorder.ActualHeight * dpi.DpiScaleY);
        return x >= rect.Left && x <= rect.Right && y >= rect.Top && y <= rect.Top + capHeight;
    }

    private void OtpStackWindow_SourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmNcHitTest && !_closing)
        {
            var value = lParam.ToInt64();
            var x = (short)(value & 0xFFFF);
            var y = (short)((value >> 16) & 0xFFFF);
            if (!IsPointInContent(x, y))
            {
                handled = true;
                return new IntPtr(HtTransparent);
            }
        }

        return IntPtr.Zero;
    }

    private void OtpStackWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseStack();
        }
    }

    private void OtpStackWindow_Closed(object? sender, EventArgs e)
    {
        _closing = true;
        _hoverTimer.Stop();
        _source?.RemoveHook(WndProc);
        _source = null;
        foreach (var card in _cards.ToList())
        {
            DetachCard(card);
        }

        _cards.Clear();
    }
}
