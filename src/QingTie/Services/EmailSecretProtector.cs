using System.Security.Cryptography;
using System.Text;

namespace QingTie.Services;

/// <summary>Protects the QQ Mail authorization code with the current Windows user's DPAPI key.</summary>
public static class EmailSecretProtector
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("QingTie.EmailOtp.v1");

    public static string Protect(string secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return string.Empty;
        }

        var encrypted = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(secret),
            Entropy,
            DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    public static string Unprotect(string? protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue))
        {
            return string.Empty;
        }

        try
        {
            var encrypted = Convert.FromBase64String(protectedValue);
            var plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return string.Empty;
        }
    }
}
