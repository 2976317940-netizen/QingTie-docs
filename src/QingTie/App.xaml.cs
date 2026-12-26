using System.IO;
using System.Windows;
using System.Windows.Threading;
using QingTie.Models;
using QingTie.Services;
using QingTie.Views;

namespace QingTie;

public partial class App : Application
{
    public static App Instance { get; private set; } = null!;
    public static uint ShowDashboardMessage { get; private set; }

    public static readonly string[] AccentPalette =
    {
        "#F26A4B", "#E3A33B", "#2F8F6B", "#3C82C7", "#8264CC", "#58717F"
    };

    private Mutex? _singleInstanceMutex;
    private bool _ownsMutex;
    private bool _exiting;
    private bool _handlingPaste;
    private OtpStackWindow? _otpStackWindow;

    public AppDataStore Store { get; private set; } = null!;
    public OtpHistoryStore OtpHistory { get; private set; } = null!;
    public AppSettings Settings => Store.Data.Settings;
    public List<Snippet> Snippets => Store.Data.Snippets;
    public KeyboardHook Hook { get; private set; } = null!;
    public MouseTriggerHook MouseHook { get; private set; } = null!;
    public PhoneRelayService PhoneRelay { get; private set; } = null!;
    public EmailOtpService EmailOtp { get; private set; } = null!;
    public TrayService Tray { get; private set; } = null!;
    public new MainWindow MainWindow { get; private set; } = null!;
    public PaletteWindow Palette { get; private set; } = null!;
    public string? LastError { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Instance = this;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        ShowDashboardMessage = NativeMethods.RegisterWindowMessage("QingTie.ShowDashboard.v1");

        var instanceKey = Environment.GetEnvironmentVariable("QINGTIE_INSTANCE_KEY")?.Trim();
        if (!string.IsNullOrEmpty(instanceKey))
        {
            instanceKey = new string(instanceKey
                .Select(ch => char.IsLetterOrDigit(ch) || ch is '.' or '-' or '_' ? ch : '_')
                .ToArray());
        }

        var mutexName = string.IsNullOrEmpty(instanceKey)
            ? "QingTie.SingleInstance"
            : "QingTie." + instanceKey;
        _singleInstanceMutex = new Mutex(initiallyOwned: true, @"Local\" + mutexName, out var createdNew);
        if (!createdNew)
        {
            NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, ShowDashboardMessage, IntPtr.Zero, IntPtr.Zero);
            Shutdown();
            return;
        }

        _ownsMutex = true;

        try
        {
            var args = Environment.GetCommandLineArgs();
            var dataDirectory = ResolveDataDirectory(args);
            Store = new AppDataStore(dataDirectory);
            AppLog.Initialize(dataDirectory);
            OtpHistory = new OtpHistoryStore(dataDirectory);
            AppLog.Info($"轻贴 {typeof(App).Assembly.GetName().Version} 启动，数据目录：{dataDirectory}");

            Hook = new KeyboardHook(
                TriggerKeys.ToVirtualKey(Settings.TriggerKey),
                Settings.DoubleTapWindowMs);
            Hook.SetEnabled(Settings.KeyboardEnabled);
            Hook.DoubleTapped += OnDoubleTapped;
            var hookInstalled = Hook.Install();

            MouseHook = new MouseTriggerHook();
            MouseHook.Configure(Settings.MouseTrigger, Settings.DoubleTapWindowMs);
            MouseHook.SetEnabled(Settings.MouseEnabled);
            MouseHook.DoubleTapped += OnMouseDoubleTapped;
            var mouseHookInstalled = MouseHook.Install();

            Palette = new PaletteWindow();
            Palette.SnippetActivated += OnPaletteSnippetActivated;
            Palette.OpenDashboardRequested += OnPaletteOpenDashboard;

            MainWindow = new MainWindow();
            Tray = new TrayService(this);
            PhoneRelay = new PhoneRelayService();
            PhoneRelay.OtpReceived += OnPhoneOtpReceived;
            if (Settings.PhoneRelayEnabled)
            {
                TryStartPhoneRelay(out _);
            }

            EmailOtp = new EmailOtpService();
            EmailOtp.OtpReceived += OnEmailOtpReceived;
            if (Settings.EmailOtpEnabled)
            {
                TryStartEmailOtp(out _);
            }

            SessionEnding += (_, _) =>
            {
                _exiting = true;
                if (MainWindow is not null)
                {
                    MainWindow.AllowClose = true;
                }
            };

            var startMinimized = args.Any(arg =>
                string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));
            if (!startMinimized)
            {
                MainWindow.ShowFromTray();
            }

            if (!hookInstalled || !mouseHookInstalled)
            {
                ShowMainWindow();
                var failures = new List<string>();
                if (!hookInstalled)
                {
                    failures.Add($"键盘 {Hook.LastError}");
                }

                if (!mouseHookInstalled)
                {
                    failures.Add($"鼠标 {MouseHook.LastError}");
                }

                MainWindow.ShowToast(
                    $"全局输入监听启动失败（{string.Join("，", failures)}）。请重新启动轻贴，或检查安全软件是否拦截了输入监听。",
                    isError: true);
            }

            if (Store.HadLoadError)
            {
                ShowMainWindow();
                MainWindow.ShowToast(
                    "本地数据文件无法读取，原文件已备份，现已使用新的内容库。",
                    isError: true);
            }
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            MessageBox.Show(
                $"轻贴启动失败：\n{ex.Message}",
                "轻贴",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            _exiting = true;
            Shutdown(1);
        }
    }

    private static string ResolveDataDirectory(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--data-dir", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                return Path.GetFullPath(args[i + 1]);
            }
        }

        var fromEnvironment = Environment.GetEnvironmentVariable("QINGTIE_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.flag")))
        {
            return Path.Combine(AppContext.BaseDirectory, "portable-data");
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QingTie");
    }

    private void OnDoubleTapped()
    {
        var cleanupSpace = Settings.TriggerKey == TriggerKeys.Space;
        Dispatcher.BeginInvoke(
            async () => await HandleTriggerAsync(cleanupSpace),
            DispatcherPriority.Input);
    }

    private void OnMouseDoubleTapped()
    {
        Dispatcher.BeginInvoke(
            async () => await HandleTriggerAsync(cleanupSpace: false),
            DispatcherPriority.Input);
    }

    private async Task HandleTriggerAsync(bool cleanupSpace)
    {
        if (_exiting || _handlingPaste || Palette is null || Palette.IsOpen)
        {
            return;
        }

        var target = NativeMethods.GetForegroundWindow();
        if (target == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.GetWindowThreadProcessId(target, out var targetProcessId);
        if (targetProcessId == (uint)Environment.ProcessId)
        {
            return;
        }

        try
        {
            if (cleanupSpace)
            {
                // The first space has already reached the target window. The hook
                // swallowed the second one, so erase the first before showing the panel.
                if (!NativeMethods.SendKeyTap(NativeMethods.VK_BACK))
                {
                    return;
                }

                await Task.Delay(32);
                if (_exiting || Palette.IsOpen || NativeMethods.GetForegroundWindow() != target)
                {
                    return;
                }
            }

            Palette.Open(target, Snippets, Settings.AutoPaste, Settings.PopupPosition);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
    }

    private async void OnPaletteSnippetActivated(Snippet snippet, IntPtr targetWindow)
    {
        if (_handlingPaste)
        {
            return;
        }

        _handlingPaste = true;
        try
        {
            if (Settings.AutoPaste)
            {
                var outcome = await PasteService.CopyAndPasteAsync(targetWindow, snippet.Content);
                if (outcome.Copied)
                {
                    MarkSnippetUsed(snippet);
                }

                if (!string.IsNullOrWhiteSpace(outcome.Message))
                {
                    ReportPasteProblem(outcome.Message);
                }
            }
            else
            {
                if (PasteService.TryCopyToClipboard(snippet.Content, out var error))
                {
                    MarkSnippetUsed(snippet);
                    NativeMethods.RestoreForegroundWindow(targetWindow);
                }
                else
                {
                    ReportPasteProblem(error ?? "复制失败，请稍后再试。");
                }
            }
        }
        catch (Exception ex)
        {
            ReportPasteProblem($"粘贴时发生错误：{ex.Message}");
        }
        finally
        {
            _handlingPaste = false;
        }
    }

    private void OnPaletteOpenDashboard()
    {
        ShowMainWindow();
    }

    private void ReportPasteProblem(string message)
    {
        LastError = message;
        Tray?.ShowBalloon(message);
        ShowMainWindow();
        MainWindow.ShowToast(message, isError: true);
    }

    public void MarkSnippetUsed(Snippet snippet)
    {
        SnippetUsage.MarkUsed(Snippets, snippet);
        SaveData();
        MainWindow?.RefreshLibrary();
    }

    public bool SaveData()
    {
        try
        {
            Store.Save();
            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            MainWindow?.ShowToast($"保存失败：{ex.Message}", isError: true);
            return false;
        }
    }

    public void SetKeyboardEnabled(bool enabled)
    {
        Settings.KeyboardEnabled = enabled;
        Hook.SetEnabled(enabled);
        SaveData();
        Tray?.Refresh();
        MainWindow?.SyncSettingsUi();
    }

    public void SetMouseEnabled(bool enabled)
    {
        Settings.MouseEnabled = enabled;
        MouseHook.SetEnabled(enabled);
        SaveData();
        Tray?.Refresh();
        MainWindow?.SyncSettingsUi();
    }

    public bool EnablePhoneRelay(out string error)
    {
        var started = TryStartPhoneRelay(out error);
        MainWindow?.SyncSettingsUi();
        return started;
    }

    private bool TryStartPhoneRelay(out string error)
    {
        error = string.Empty;
        if (PhoneRelay.IsRunning)
        {
            return true;
        }

        var key = Settings.PhoneRelayKey;
        if (!PhoneRelayProtocol.IsValidKey(key))
        {
            key = PhoneRelayProtocol.CreateKeyHex();
            Settings.PhoneRelayKey = key;
        }

        var startPort = Settings.PhoneRelayPort is >= 1024 and <= 65535
            ? Settings.PhoneRelayPort
            : PhoneRelayProtocol.DefaultPort;
        for (var offset = 0; offset < 20 && startPort + offset <= 65535; offset++)
        {
            var port = startPort + offset;
            if (PhoneRelay.Start(port, key))
            {
                Settings.PhoneRelayEnabled = true;
                Settings.PhoneRelayPort = port;
                SaveData();
                AppLog.Info($"手机验证码接力已开启，监听端口 {port}");
                return true;
            }
        }

        error = $"无法启动手机验证码接收服务（从端口 {startPort} 起尝试）：{PhoneRelay.LastError}";
        AppLog.Error(error);
        return false;
    }

    public void DisablePhoneRelay()
    {
        PhoneRelay.Stop();
        Settings.PhoneRelayEnabled = false;
        SaveData();
        AppLog.Info("手机验证码接力已停用");
        MainWindow?.SyncSettingsUi();
    }

    public bool EnableEmailOtp(string address, string authCode, out string error)
    {
        error = string.Empty;
        address = address.Trim();
        if (!EmailOtpService.IsSupportedAddress(address))
        {
            error = "请输入正确的 QQ 邮箱或 Foxmail 邮箱地址，例如 123456@qq.com。";
            return false;
        }

        authCode = authCode.Trim();
        if (string.IsNullOrWhiteSpace(authCode))
        {
            error = "请输入 QQ 邮箱的 IMAP 授权码。";
            return false;
        }

        EmailOtp.Stop();
        Settings.EmailOtpAddress = address;
        Settings.EmailOtpProtectedSecret = EmailSecretProtector.Protect(authCode);
        Settings.EmailOtpEnabled = true;
        SaveData();
        if (!EmailOtp.Start(address, authCode))
        {
            error = "启动邮箱验证码接收失败。";
            AppLog.Error(error);
            return false;
        }

        AppLog.Info($"邮箱验证码接力已开启：{address}");
        MainWindow?.SyncSettingsUi();
        return true;
    }

    public void DisableEmailOtp()
    {
        EmailOtp.Stop();
        Settings.EmailOtpEnabled = false;
        SaveData();
        AppLog.Info("邮箱验证码接力已停用");
        MainWindow?.SyncSettingsUi();
    }

    private bool TryStartEmailOtp(out string error)
    {
        error = string.Empty;
        if (EmailOtp.IsRunning)
        {
            return true;
        }

        var address = Settings.EmailOtpAddress;
        if (!EmailOtpService.IsSupportedAddress(address))
        {
            error = "QQ 邮箱地址无效，请在邮箱验证码页面重新填写。";
            return false;
        }

        var authCode = EmailSecretProtector.Unprotect(Settings.EmailOtpProtectedSecret);
        if (string.IsNullOrEmpty(authCode))
        {
            error = "没有找到可用的邮箱授权码，请在邮箱验证码页面重新填写。";
            return false;
        }

        if (!EmailOtp.Start(address, authCode))
        {
            error = "启动邮箱验证码接收失败。";
            AppLog.Error(error);
            return false;
        }

        return true;
    }

    public bool RegeneratePhoneRelayKey(out string error)
    {
        error = string.Empty;
        var wasRunning = PhoneRelay.IsRunning;
        PhoneRelay.Stop();
        Settings.PhoneRelayKey = PhoneRelayProtocol.CreateKeyHex();
        Settings.PhoneRelayEnabled = wasRunning;
        SaveData();
        var restarted = !wasRunning || TryStartPhoneRelay(out error);
        MainWindow?.SyncSettingsUi();
        return restarted;
    }

    private void OnPhoneOtpReceived(PhoneOtp otp)
    {
        if (_exiting)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() => ShowPhoneOtp(otp)), DispatcherPriority.Normal);
    }

    public void ShowPhoneOtp(PhoneOtp otp)
    {
        ShowOtpCore(otp, "phone", "手机验证码", "短信来源 · ");
    }

    private void OnEmailOtpReceived(EmailOtpMessage message)
    {
        if (_exiting)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() => ShowEmailOtp(message)), DispatcherPriority.Normal);
    }

    public void ShowEmailOtp(EmailOtpMessage message)
    {
        ShowOtpCore(
            new PhoneOtp(message.Code, message.Sender, "QQ Mail", message.ValidForSeconds),
            "email",
            "邮箱验证码",
            "邮件来源 · ");
    }

    private void ShowOtpCore(PhoneOtp otp, string channel, string channelLabel, string sourcePrefix)
    {
        if (_exiting)
        {
            return;
        }

        try
        {
            OtpHistory.Add(new OtpHistoryEntry
            {
                ReceivedAt = DateTimeOffset.Now,
                Channel = channel,
                Sender = otp.Sender,
                Code = otp.Code,
                ValidForSeconds = OtpValidityParser.NormalizeIncoming(otp.ValidForSeconds)
            });
            AppLog.Info(
                $"收到{channelLabel}：来源 {otp.Sender} · 验证码 {otp.Code} · 有效期 {OtpValidityParser.Describe(otp.ValidForSeconds)}");
        }
        catch
        {
            // History or log failure must never prevent showing the OTP.
        }

        var target = GetExternalForegroundWindow();
        if (_otpStackWindow is null)
        {
            var stack = new OtpStackWindow();
            stack.Closed += (_, _) =>
            {
                if (ReferenceEquals(_otpStackWindow, stack))
                {
                    _otpStackWindow = null;
                }
            };
            _otpStackWindow = stack;
            stack.AddOtp(otp, target, channelLabel, sourcePrefix);
            stack.Show();
            stack.PositionToCorner(target);
            stack.StartHoverPolling();
        }
        else
        {
            _otpStackWindow.AddOtp(otp, target, channelLabel, sourcePrefix);
            _otpStackWindow.PositionToCorner(target);
        }
    }

    private static IntPtr GetExternalForegroundWindow()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        return processId == (uint)Environment.ProcessId ? IntPtr.Zero : foreground;
    }

    public void SetAutoPaste(bool autoPaste)
    {
        Settings.AutoPaste = autoPaste;
        SaveData();
        MainWindow?.SyncSettingsUi();
    }

    public bool TryApplySettings(AppSettings next, out string error)
    {
        error = string.Empty;

        if (next.LaunchAtStartup != Settings.LaunchAtStartup)
        {
            try
            {
                StartupService.SetEnabled(next.LaunchAtStartup);
            }
            catch (Exception ex)
            {
                error = $"无法修改开机自启设置：{ex.Message}";
                return false;
            }
        }

        if (!TriggerKeys.IsKnown(next.TriggerKey))
        {
            next.TriggerKey = TriggerKeys.Space;
        }

        next.DoubleTapWindowMs = Math.Clamp(next.DoubleTapWindowMs, 200, 600);

        Settings.KeyboardEnabled = next.KeyboardEnabled;
        Settings.MouseEnabled = next.MouseEnabled;
        Settings.TriggerKey = next.TriggerKey;
        Settings.MouseTrigger = MouseTriggers.Normalize(next.MouseTrigger);
        Settings.PopupPosition = PopupPositions.Normalize(next.PopupPosition);
        Settings.DoubleTapWindowMs = next.DoubleTapWindowMs;
        Settings.AutoPaste = next.AutoPaste;
        Settings.LaunchAtStartup = next.LaunchAtStartup;
        Settings.MinimizeToTray = next.MinimizeToTray;
        Settings.ConfirmBeforeDelete = next.ConfirmBeforeDelete;

        Hook.Configure(
            TriggerKeys.ToVirtualKey(Settings.TriggerKey),
            Settings.DoubleTapWindowMs);
        Hook.SetEnabled(Settings.KeyboardEnabled);
        MouseHook.Configure(Settings.MouseTrigger, Settings.DoubleTapWindowMs);
        MouseHook.SetEnabled(Settings.MouseEnabled);

        if (!SaveData())
        {
            error = $"设置已在本机生效，但写入配置文件失败：{LastError}";
            Tray?.Refresh();
            MainWindow?.SyncSettingsUi();
            return false;
        }

        Tray?.Refresh();
        MainWindow?.SyncSettingsUi();
        return true;
    }

    public string GetSuggestedAccent(Snippet? existing)
    {
        if (existing is not null && !string.IsNullOrWhiteSpace(existing.AccentHex))
        {
            return existing.AccentHex;
        }

        return AccentPalette[Snippets.Count % AccentPalette.Length];
    }

    public void ShowMainWindow()
    {
        MainWindow?.ShowFromTray();
    }

    public void OpenSettingsFromTray()
    {
        ShowMainWindow();
        MainWindow.OpenSettingsDialog();
    }

    public void ExitApp()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        if (MainWindow is not null)
        {
            MainWindow.AllowClose = true;
            MainWindow.Close();
        }

        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsMutex)
        {
            try
            {
                Store?.Save();
            }
            catch
            {
                // Nothing else to persist while the process is already exiting.
            }

            try
            {
                _otpStackWindow?.Close();
            }
            catch
            {
            }

            try
            {
                PhoneRelay?.Dispose();
            }
            catch
            {
            }

            try
            {
                EmailOtp?.Dispose();
            }
            catch
            {
            }

            try
            {
                Hook?.Dispose();
            }
            catch
            {
            }

            try
            {
                MouseHook?.Dispose();
            }
            catch
            {
            }

            try
            {
                Palette?.ForceClose();
            }
            catch
            {
            }

            try
            {
                Tray?.Dispose();
            }
            catch
            {
            }

            try
            {
                _singleInstanceMutex?.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
        }

        try
        {
            _singleInstanceMutex?.Dispose();
        }
        catch
        {
        }

        base.OnExit(e);
    }
}
