using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QingTie.Services;

public sealed record PhoneOtp(string Code, string Sender, string Device, int ValidForSeconds = 300);

public static class PhoneRelayProtocol
{
    public const string AppMarker = "qingtie-otp";
    public const int Version = 1;
    public const int DefaultPort = 48123;
    public const int KeyBytes = 32;
    private const int NonceBytes = 12;
    private const int TagBytes = 16;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static string CreateKeyHex() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes)).ToLowerInvariant();

    public static bool IsValidKey(string? keyHex)
    {
        if (keyHex is null || keyHex.Length != KeyBytes * 2)
        {
            return false;
        }

        foreach (var ch in keyHex)
        {
            if (!Uri.IsHexDigit(ch))
            {
                return false;
            }
        }

        return true;
    }

    public static string BuildPairingJson(IEnumerable<string> hosts, int port, string keyHex)
    {
        var cleanHosts = hosts
            .Where(host => !string.IsNullOrWhiteSpace(host))
            .Select(host => host.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["app"] = AppMarker,
            ["v"] = Version,
            ["hosts"] = cleanHosts,
            ["port"] = port,
            ["key"] = keyHex
        });
    }

    public static string BuildOtpJson(string code, string sender, string device) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["type"] = "otp",
            ["code"] = code,
            ["sender"] = sender,
            ["device"] = device,
            ["ts"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        });

    /// <summary>
    /// Wraps a plaintext payload in an AES-256-GCM envelope. The pairing key is
    /// only carried inside the QR code; it never travels over the network.
    /// </summary>
    public static string CreateEnvelope(string keyHex, string plaintext)
    {
        if (!IsValidKey(keyHex))
        {
            throw new ArgumentException("Invalid pairing key.", nameof(keyHex));
        }

        var key = Convert.FromHexString(keyHex);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagBytes];
        using (var aes = new AesGcm(key, TagBytes))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }

        var payload = new byte[cipher.Length + tag.Length];
        Buffer.BlockCopy(cipher, 0, payload, 0, cipher.Length);
        Buffer.BlockCopy(tag, 0, payload, cipher.Length, tag.Length);
        var envelope = new Envelope
        {
            V = Version,
            Nonce = Convert.ToBase64String(nonce),
            Data = Convert.ToBase64String(payload)
        };
        return JsonSerializer.Serialize(envelope);
    }

    public static bool TryOpenEnvelope(string keyHex, string envelopeJson, out string plaintext, out string error)
    {
        plaintext = string.Empty;
        error = string.Empty;
        if (!IsValidKey(keyHex))
        {
            error = "配对密钥无效。";
            return false;
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(envelopeJson, JsonOptions);
            if (envelope is null || envelope.V != Version ||
                string.IsNullOrWhiteSpace(envelope.Nonce) || string.IsNullOrWhiteSpace(envelope.Data))
            {
                error = "消息格式无效。";
                return false;
            }

            var nonce = Convert.FromBase64String(envelope.Nonce);
            var payload = Convert.FromBase64String(envelope.Data);
            if (nonce.Length != NonceBytes || payload.Length < TagBytes + 1)
            {
                error = "消息长度无效。";
                return false;
            }

            var cipher = payload.AsSpan(0, payload.Length - TagBytes).ToArray();
            var tag = payload.AsSpan(payload.Length - TagBytes).ToArray();
            var plain = new byte[cipher.Length];
            using (var aes = new AesGcm(Convert.FromHexString(keyHex), TagBytes))
            {
                aes.Decrypt(nonce, cipher, tag, plain);
            }

            plaintext = Encoding.UTF8.GetString(plain);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or CryptographicException or ArgumentException)
        {
            error = "配对密钥不匹配，或消息已损坏。";
            return false;
        }
    }

    public static bool TryParseOtp(string plaintext, out PhoneOtp otp, out string error)
    {
        otp = null!;
        error = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(plaintext);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !TryGetString(root, "code", out var code) ||
                code.Length is < 4 or > 8 ||
                !code.All(char.IsAsciiDigit))
            {
                error = "验证码格式无效。";
                return false;
            }

            TryGetString(root, "sender", out var sender);
            TryGetString(root, "device", out var device);
            var validForSeconds = OtpValidityParser.DefaultSeconds;
            if (root.TryGetProperty("ttl", out var ttlElement) &&
                ttlElement.ValueKind == JsonValueKind.Number &&
                ttlElement.TryGetInt32(out var ttl) && ttl > 0)
            {
                validForSeconds = OtpValidityParser.NormalizeIncoming(ttl);
            }

            otp = new PhoneOtp(code, SanitizeLabel(sender, 32), SanitizeLabel(device, 32), validForSeconds);
            return true;
        }
        catch (JsonException)
        {
            error = "验证码消息格式无效。";
            return false;
        }
    }

    private static bool TryGetString(JsonElement root, string name, out string value)
    {
        value = string.Empty;
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = (element.GetString() ?? string.Empty).Trim();
        return true;
    }

    private static string SanitizeLabel(string value, int maxLength)
    {
        var clean = new string(value
            .Where(ch => !char.IsControl(ch))
            .ToArray())
            .Trim();
        return clean.Length <= maxLength ? clean : clean[..maxLength];
    }

    private sealed class Envelope
    {
        [JsonPropertyName("v")]
        public int V { get; set; }

        [JsonPropertyName("nonce")]
        public string? Nonce { get; set; }

        [JsonPropertyName("data")]
        public string? Data { get; set; }
    }
}
