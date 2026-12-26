using System.Text.RegularExpressions;

namespace QingTie.Services;

/// <summary>Reads the validity window stated in a verification SMS / email.</summary>
public static class OtpValidityParser
{
    public const int DefaultSeconds = 300;
    private const int MinSeconds = 15;
    private const int MaxSeconds = 3600;

    private static readonly RegexOptions Options =
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant;

    private static readonly Regex[] Patterns =
    {
        new("(?:有效|有效时间|有效期|有效期限)\\s*(?:为|是|:|：)?\\s*(\\d{1,3})\\s*(分钟|秒)\\s*(?:内)?\\s*(?:有效|过期|失效)?", Options),
        new("(\\d{1,3})\\s*(分钟|秒)\\s*(?:内|之内)?\\s*(?:有效|过期|失效)", Options),
        new("(?:请在|在|于|请于)\\s*(\\d{1,3})\\s*(分钟|秒)\\s*(?:内|之内)", Options),
        new("(?:valid\\s+for|expires?\\s+in|within)\\s+(\\d{1,3})\\s*(minutes?|mins?|seconds?|secs?)", Options),
        new("(\\d{1,3})\\s*(minutes?|mins?|seconds?|secs?)\\s*(?:valid|to\\s+use|before)", Options)
    };

    /// <summary>Returns seconds, or 0 when no valid duration is stated.</summary>
    public static int ExtractSeconds(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var normalized = Normalize(text);
        foreach (var pattern in Patterns)
        {
            foreach (Match match in pattern.Matches(normalized))
            {
                if (!int.TryParse(match.Groups[1].Value, out var value))
                {
                    continue;
                }

                var unit = match.Groups[2].Value;
                var seconds = value * (unit.StartsWith("分", StringComparison.Ordinal) ||
                                       unit.StartsWith("min", StringComparison.OrdinalIgnoreCase)
                    ? 60
                    : 1);
                if (seconds is >= MinSeconds and <= MaxSeconds)
                {
                    return seconds;
                }
            }
        }

        return 0;
    }

    public static int ExtractSecondsOrDefault(string? text)
    {
        var seconds = ExtractSeconds(text);
        return seconds > 0 ? seconds : DefaultSeconds;
    }

    public static int NormalizeIncoming(int seconds)
    {
        return seconds is >= MinSeconds and <= MaxSeconds ? seconds : DefaultSeconds;
    }

    public static string Describe(int seconds)
    {
        seconds = NormalizeIncoming(seconds);
        return seconds % 60 == 0 ? $"{seconds / 60} 分钟" : $"{seconds} 秒";
    }

    private static string Normalize(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch >= '\uFF10' && ch <= '\uFF19')
            {
                builder.Append((char)('0' + (ch - '\uFF10')));
            }
            else if (ch == '\uFF1A')
            {
                builder.Append(':');
            }
            else if (ch is '\u00A0' or '\u3000')
            {
                builder.Append(' ');
            }
            else if (ch is '\u200B' or '\u200C' or '\u200D' or '\uFEFF')
            {
            }
            else
            {
                builder.Append(ch);
            }
        }

        return builder.ToString();
    }
}
