using System.IO;
using System.Net.Mail;
using System.Net.Sockets;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;

namespace QingTie.Services;

/// <summary>
/// Polls the QQ Mail inbox over TLS with the user's IMAP authorization code.
/// Email bodies are read only into memory to extract a code and are never saved.
/// </summary>
public sealed class EmailOtpService : IDisposable
{
    public const string ImapHost = "imap.qq.com";
    public const int ImapPort = 993;
    private const int PollIntervalSeconds = 6;

    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private bool _disposed;

    public event Action<EmailOtpMessage>? OtpReceived;
    public event Action? StatusChanged;

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _cts is not null;
            }
        }
    }

    public string? LastError { get; private set; }
    public DateTime? LastCheckedUtc { get; private set; }

    public static bool IsSupportedAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return false;
        }

        try
        {
            var parsed = new MailAddress(address.Trim());
            return parsed.Address == address.Trim() &&
                   (parsed.Host.Equals("qq.com", StringComparison.OrdinalIgnoreCase) ||
                    parsed.Host.Equals("foxmail.com", StringComparison.OrdinalIgnoreCase));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public bool Start(string address, string authCode)
    {
        if (_disposed || !IsSupportedAddress(address) || string.IsNullOrWhiteSpace(authCode))
        {
            return false;
        }

        lock (_gate)
        {
            StopLocked();
            LastError = null;
            LastCheckedUtc = null;
            var cts = new CancellationTokenSource();
            _cts = cts;
            _ = Task.Run(() => RunAsync(address.Trim(), authCode, cts.Token), CancellationToken.None);
            return true;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            StopLocked();
        }
    }

    private void StopLocked()
    {
        var cts = _cts;
        _cts = null;
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch
        {
        }

        cts.Dispose();
    }

    private async Task RunAsync(string address, string authCode, CancellationToken token)
    {
        string? lastLoggedError = null;
        while (!token.IsCancellationRequested)
        {
            ImapClient? client = null;
            try
            {
                client = new ImapClient();
                await client.ConnectAsync(ImapHost, ImapPort, SecureSocketOptions.SslOnConnect, token)
                    .ConfigureAwait(false);
                await client.AuthenticateAsync(address, authCode, token).ConfigureAwait(false);
                var inbox = client.Inbox;
                await inbox.OpenAsync(FolderAccess.ReadOnly, token).ConfigureAwait(false);

                var uidValidity = inbox.UidValidity;
                var allUids = await inbox.SearchAsync(SearchQuery.All, token).ConfigureAwait(false);
                var lastUid = allUids.Count > 0 ? allUids.Max(uid => uid.Id) : 0u;
                LastError = null;
                LastCheckedUtc = DateTime.UtcNow;
                if (lastLoggedError is not null)
                {
                    AppLog.Info("QQ 邮箱连接已恢复，继续监听新邮件");
                    lastLoggedError = null;
                }
                else
                {
                    AppLog.Info($"QQ 邮箱连接成功：{ImapHost}:{ImapPort}（{address}），开始监听新邮件");
                }
                StatusChanged?.Invoke();

                while (!token.IsCancellationRequested)
                {
                    if (inbox.UidValidity != uidValidity)
                    {
                        uidValidity = inbox.UidValidity;
                        allUids = await inbox.SearchAsync(SearchQuery.All, token).ConfigureAwait(false);
                        lastUid = allUids.Count > 0 ? allUids.Max(uid => uid.Id) : 0u;
                    }

                    var recent = await inbox.SearchAsync(
                        SearchQuery.DeliveredAfter(DateTime.UtcNow.AddMinutes(-30)),
                        token).ConfigureAwait(false);
                    foreach (var uid in recent.Where(uid => uid.Id > lastUid).OrderBy(uid => uid.Id))
                    {
                        try
                        {
                            var message = await inbox.GetMessageAsync(uid, token).ConfigureAwait(false);
                            var hit = EmailOtpParser.Extract(message);
                            if (hit is not null && message.Date >= DateTimeOffset.UtcNow.AddMinutes(-15))
                            {
                                try
                                {
                                    OtpReceived?.Invoke(hit);
                                }
                                catch
                                {
                                    // A UI subscriber must never stop the mailbox poller.
                                }
                            }
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            // A malformed message must not stall newer mail. Keep going.
                        }

                        lastUid = Math.Max(lastUid, uid.Id);
                    }

                    LastCheckedUtc = DateTime.UtcNow;
                    StatusChanged?.Invoke();
                    await Task.Delay(TimeSpan.FromSeconds(PollIntervalSeconds), token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                LastError = DescribeError(ex);
                if (!string.Equals(lastLoggedError, LastError, StringComparison.Ordinal))
                {
                    AppLog.Warn("QQ 邮箱：" + LastError);
                    lastLoggedError = LastError;
                }
                StatusChanged?.Invoke();
                if (client is not null)
                {
                    try
                    {
                        if (client.IsConnected)
                        {
                            client.Disconnect(true);
                        }
                    }
                    catch
                    {
                    }

                    client.Dispose();
                    client = null;
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }
            finally
            {
                if (client is not null)
                {
                    try
                    {
                        if (client.IsConnected)
                        {
                            client.Disconnect(true);
                        }
                    }
                    catch
                    {
                    }

                    client.Dispose();
                }
            }
        }
    }

    private static string DescribeError(Exception exception)
    {
        if (exception is AuthenticationException ||
            exception.Message.Contains("authentication", StringComparison.OrdinalIgnoreCase) ||
            exception.Message.Contains("login", StringComparison.OrdinalIgnoreCase))
        {
            return "QQ 邮箱授权码不正确或已失效，请重新生成授权码。";
        }

        if (exception is SocketException or IOException or TimeoutException)
        {
            return "连接不上 QQ 邮箱，请检查网络后自动重试。";
        }

        return "QQ 邮箱连接异常，稍后自动重试：" + exception.Message;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }
}
