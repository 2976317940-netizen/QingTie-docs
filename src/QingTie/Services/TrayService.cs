using QingTie.Models;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace QingTie.Services;

public sealed class TrayService : IDisposable
{
    private readonly App _app;
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _menu;
    private readonly WinForms.ToolStripMenuItem _keyboardToggleItem;
    private readonly WinForms.ToolStripMenuItem _mouseToggleItem;
    private readonly Drawing.Icon _icon;
    private bool _disposed;

    public TrayService(App app)
    {
        _app = app;

        _icon = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? string.Empty)
                ?? (Drawing.Icon)Drawing.SystemIcons.Application.Clone();

        _menu = new WinForms.ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = true,
            Font = new Drawing.Font("Microsoft YaHei UI", 9.5f)
        };

        var openItem = new WinForms.ToolStripMenuItem("打开轻贴");
        openItem.Click += (_, _) => RunOnUi(() => _app.ShowMainWindow());

        _keyboardToggleItem = new WinForms.ToolStripMenuItem();
        _keyboardToggleItem.Click += (_, _) =>
            RunOnUi(() => _app.SetKeyboardEnabled(!_app.Settings.KeyboardEnabled));

        _mouseToggleItem = new WinForms.ToolStripMenuItem();
        _mouseToggleItem.Click += (_, _) =>
            RunOnUi(() => _app.SetMouseEnabled(!_app.Settings.MouseEnabled));

        var settingsItem = new WinForms.ToolStripMenuItem("偏好设置…");
        settingsItem.Click += (_, _) => RunOnUi(() => _app.OpenSettingsFromTray());

        var exitItem = new WinForms.ToolStripMenuItem("退出轻贴");
        exitItem.Click += (_, _) => RunOnUi(() => _app.ExitApp());

        _menu.Items.Add(openItem);
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add(_keyboardToggleItem);
        _menu.Items.Add(_mouseToggleItem);
        _menu.Items.Add(settingsItem);
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _icon,
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => RunOnUi(() => _app.ShowMainWindow());

        Refresh();
    }

    public void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var gesture = TriggerKeys.Get(_app.Settings.TriggerKey).Gesture;
        var mouseGesture = MouseTriggers.DisplayName(_app.Settings.MouseTrigger);
        var activeTriggers = new List<string>();
        if (_app.Settings.KeyboardEnabled)
        {
            activeTriggers.Add(gesture);
        }

        if (_app.Settings.MouseEnabled)
        {
            activeTriggers.Add(mouseGesture);
        }

        _notifyIcon.Text = activeTriggers.Count == 0
            ? "轻贴 · 触发已全部关闭"
            : $"轻贴 · {string.Join(" / ", activeTriggers)}唤起";
        _keyboardToggleItem.Text = $"键盘触发 · {gesture}";
        _keyboardToggleItem.Checked = _app.Settings.KeyboardEnabled;
        _mouseToggleItem.Text = $"鼠标触发 · {mouseGesture}";
        _mouseToggleItem.Checked = _app.Settings.MouseEnabled;
    }

    public void ShowBalloon(string message)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _notifyIcon.ShowBalloonTip(3200, "轻贴", message, WinForms.ToolTipIcon.Warning);
        }
        catch
        {
            // A toast in the main window is still shown as a fallback.
        }
    }

    private void RunOnUi(Action action)
    {
        _app.Dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}
