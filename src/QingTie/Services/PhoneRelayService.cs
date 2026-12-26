using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace QingTie.Services;

/// <summary>
/// Local LAN receiver for the Android companion. It accepts one AES-GCM
/// encrypted line per connection, validates the OTP, acks it and raises
/// <see cref="OtpReceived"/>. Nothing is forwarded to the internet.
/// </summary>
public sealed class PhoneRelayService : IDisposable
{
    private const int MaxEnvelopeBytes = 8192;
    private const int ClientTimeoutMs = 5000;

    private readonly object _gate = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private string _keyHex = string.Empty;
    private bool _disposed;

    public event Action<PhoneOtp>? OtpReceived;

    public int Port { get; private set; }
    public string? LastError { get; private set; }
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _listener is not null;
            }
        }
    }

    public bool Start(int port, string keyHex)
    {
        if (_disposed)
        {
            LastError = "服务已释放。";
            return false;
        }

        if (!PhoneRelayProtocol.IsValidKey(keyHex))
        {
            LastError = "配对密钥无效。";
            return false;
        }

        lock (_gate)
        {
            StopLocked();
            TcpListener listener;
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, false);
                listener.Start(16);
            }
            catch (SocketException ex)
            {
                LastError = ex.Message;
                return false;
            }
            catch (ObjectDisposedException ex)
            {
                LastError = ex.Message;
                return false;
            }

            var cts = new CancellationTokenSource();
            _listener = listener;
            _cts = cts;
            _keyHex = keyHex;
            Port = port;
            LastError = null;
            _ = Task.Run(() => AcceptLoopAsync(listener, cts.Token));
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
        var listener = _listener;
        var cts = _cts;
        _listener = null;
        _cts = null;
        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
            }
        }

        if (listener is not null)
        {
            try
            {
                listener.Stop();
            }
            catch
            {
            }
        }

        cts?.Dispose();
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }

                continue;
            }

            _ = Task.Run(() => HandleClientAsync(client, token), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken token)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeoutCts.CancelAfter(ClientTimeoutMs);
                var timeout = timeoutCts.Token;
                var stream = client.GetStream();
                var line = await ReadLineAsync(stream, MaxEnvelopeBytes, timeout).ConfigureAwait(false);
                if (line is null)
                {
                    return;
                }

                string keyHex;
                lock (_gate)
                {
                    keyHex = _keyHex;
                }

                if (!PhoneRelayProtocol.TryOpenEnvelope(keyHex, line, out var plaintext, out _) ||
                    !PhoneRelayProtocol.TryParseOtp(plaintext, out var otp, out _))
                {
                    return;
                }

                var ack = PhoneRelayProtocol.CreateEnvelope(keyHex, "{\"ok\":true}");
                var reply = Encoding.UTF8.GetBytes(ack + "\n");
                await stream.WriteAsync(reply, timeout).ConfigureAwait(false);
                await stream.FlushAsync(timeout).ConfigureAwait(false);

                try
                {
                    OtpReceived?.Invoke(otp);
                }
                catch
                {
                    // A UI subscriber must never take down the listener.
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
            catch (SocketException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    private static async Task<string?> ReadLineAsync(NetworkStream stream, int maxBytes, CancellationToken token)
    {
        var buffer = new byte[maxBytes];
        var count = 0;
        while (count < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(count, buffer.Length - count), token)
                .ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            count += read;
            var newline = Array.IndexOf(buffer, (byte)'\n', 0, count);
            if (newline >= 0)
            {
                return Encoding.UTF8.GetString(buffer, 0, newline).TrimEnd('\r');
            }
        }

        return count > 0 && count < buffer.Length
            ? Encoding.UTF8.GetString(buffer, 0, count).Trim()
            : null;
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
