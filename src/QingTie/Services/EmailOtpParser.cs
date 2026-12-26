using System.Net;
using System.Text.RegularExpressions;
using MimeKit;

namespace QingTie.Services;

public sealed record EmailOtpMessage(string Code, string Sender, int ValidForSeconds = 300);

/// <summary>
/// Extracts an OTP from an email subject/body. Body text is kept in memory only;
/// nothing from the email is persisted or sent anywhere.
/// </summary>
public static class EmailOtpParser
{
    private const string Keywords =
        "验证码|校验码|动态码|动态密码|确认码|安全码|验证代码|短信密码|登录码|认证码"
        + "|verification\\s+code|security\\s+code|safety\\s+code|one[\\s-]?time\\s+(?:code|password)"
        + "|passcode|verification";

    private static readonly RegexOptions Options =
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant;

    private static readonly Regex KeywordRegex = new(Keywords, Options);
    private static readonly Regex AfterKeyword = new(
        "(?:" + Keywords + ")\\s*(?:为|是|is)?\\s*[:：]?\\s*[【\\[（(“\"]?\\s*(\\d{4,8})(?!\\d)",
        Options);
    private static readonly Regex BeforeKeyword = new(
        "(?<!\\d)(\\d{4,8})(?!\\d)\\s*[】\\]）)]?\\s*(?:(?:是|为)\\s*)?(?:您的|your\\s+)?\\(?(?:"
        + Keywords + ")",
        Options);
    private static readonly Regex Standalone = new("(?<!\\d)(\\d{4,8})(?!\\d)", Options);
    private static readonly Regex HtmlTags = new("<[^>]+>", Options);
    private static readonly Regex HiddenHtml = new(
        "<(script|style)[^>]*>.*?</\\1>", Options | RegexOptions.Singleline);

    public static EmailOtpMessage? Extract(MimeMessage message)
    {
        var subject = message.Subject ?? string.Empty;
        var from = message.From.Mailboxes.FirstOrDefault();
        var label = from?.Name?.Trim() ?? string.Empty;
        if (label.Length == 0)
        {
            label = from?.Address?.Trim() ?? string.Empty;
        }

        if (label.Length == 0)
        {
            label = subject.Trim();
        }

        if (label.Length == 0)
        {
            label = "QQ 邮箱";
        }

        var body = message.TextBody ?? string.Empty;
        if (string.IsNullOrWhiteSpace(body) && !string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            var html = HiddenHtml.Replace(message.HtmlBody, " ");
            body = WebUtility.HtmlDecode(HtmlTags.Replace(html, " "));
        }

        return Extract(subject, body, label);
    }

    public static EmailOtpMessage? Extract(string subject, string body) =>
        Extract(subject, body, string.IsNullOrWhiteSpace(subject) ? "QQ 邮箱" : subject);

    public static EmailOtpMessage? Extract(string subject, string body, string label)
    {
        var normalizedSubject = Normalize(subject);
        var combined = normalizedSubject + "\n" + Normalize(body);
        if (combined.Trim().Length == 0)
        {
            return null;
        }

        var validForSeconds = OtpValidityParser.ExtractSecondsOrDefault(combined);
        var match = AfterKeyword.Match(combined);
        if (match.Success)
        {
            return new EmailOtpMessage(match.Groups[1].Value, CleanLabel(label), validForSeconds);
        }

        match = BeforeKeyword.Match(combined);
        if (match.Success)
        {
            return new EmailOtpMessage(match.Groups[1].Value, CleanLabel(label), validForSeconds);
        }

        if (!KeywordRegex.IsMatch(combined))
        {
            return null;
        }

        string? best = null;
        var bestScore = int.MaxValue;
        foreach (Match candidate in Standalone.Matches(combined))
        {
            var code = candidate.Groups[1].Value;
            var start = candidate.Index;
            var end = start + candidate.Length;
            if (LooksLikeNonCode(combined, start, end))
            {
                continue;
            }

            var gap = NearestKeywordGap(combined, start, end);
            if (gap > 80)
            {
                continue;
            }

            var score = gap + (code.Length == 6 ? -15 : (code.Length is 4 or 8 ? 5 : 0));
            if (score < bestScore)
            {
                bestScore = score;
                best = code;
            }
        }

        return best is null ? null : new EmailOtpMessage(best, CleanLabel(label), validForSeconds);
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var ch in value)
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
                // Drop invisible formatting characters.
            }
            else
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Trim();
    }

    private static int NearestKeywordGap(string text, int codeStart, int codeEnd)
    {
        var best = int.MaxValue;
        foreach (Match keyword in KeywordRegex.Matches(text))
        {
            var gap = keyword.Index >= codeEnd
                ? keyword.Index - codeEnd
                : (codeStart >= keyword.Index + keyword.Length ? codeStart - (keyword.Index + keyword.Length) : 0);
            if (gap < best)
            {
                best = gap;
            }
        }

        return best;
    }

    private static bool LooksLikeNonCode(string text, int start, int end)
    {
        var before = Regex.Replace(text[Math.Max(0, start - 6)..start], "\\s+", "");
        var after = Regex.Replace(text[end..Math.Min(text.Length, end + 5)], "\\s+", "").ToLowerInvariant();
        foreach (var prefix in new[] { "尾号", "卡号", "账号", "手机号", "号码", "订单号", "单号", "余额" })
        {
            if (before.EndsWith(prefix, StringComparison.Ordinal) ||
                before.EndsWith(prefix + "为", StringComparison.Ordinal) ||
                before.EndsWith(prefix + ":", StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var suffix in new[] { "年", "月", "日", "元", "分钟", "小时", "秒", "天", "%", "％", "mb", "gb" })
        {
            if (after.StartsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string CleanLabel(string label)
    {
        var clean = new string(label.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
        if (clean.Length == 0)
        {
            return "QQ 邮箱";
        }

        return clean.Length <= 40 ? clean : clean[..40];
    }
}
